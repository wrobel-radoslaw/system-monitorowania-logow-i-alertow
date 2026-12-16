using System.Net;
using System.Net.Http.Json;
using ApiIntegrationTests.Infrastructure;
using backend.Data;
using backend.DTOs;
using backend.Enums;
using backend.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using Xunit;

namespace ApiIntegrationTests.Tests;

public sealed class WebhookRetryPostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:16-alpine")
        .Build();

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.MigrateAsync();
    }

    public async Task ResetDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var db = new AppDbContext(options);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM alerts; DELETE FROM events;");
    }

    public AppDbContext CreateDbContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        return new AppDbContext(options);
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }
}

internal sealed class RestartableBackendHost : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly WebhookRecorder _recorder;

    public RestartableBackendHost(string connectionString, WebhookRecorder recorder)
    {
        _connectionString = connectionString;
        _recorder = recorder;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(l => l.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning));
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
        builder.UseSetting("Webhook:Url", "http://127.0.0.1/webhook");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options =>
                options.UseNpgsql(_connectionString));

            services.AddHttpClient("Webhook")
                .ConfigurePrimaryHttpMessageHandler(() => new RecordingWebhookHandler(_recorder));
        });
    }
}

public sealed class WebhookRetryAndRestartTests : IClassFixture<WebhookRetryPostgresFixture>, IAsyncLifetime
{
    private readonly WebhookRetryPostgresFixture _dbFixture;
    private readonly WebhookRecorder _recorder = new();

    public WebhookRetryAndRestartTests(WebhookRetryPostgresFixture dbFixture)
    {
        _dbFixture = dbFixture;
    }

    public async Task InitializeAsync()
    {
        _recorder.SetResponseStatus(HttpStatusCode.OK);
        _recorder.Clear();
        await _dbFixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task AlertDispatcher_WhenWebhookReturns503TwiceThen200_RetriesAndMarksSentOnThirdAttempt()
    {
        _recorder.SetResponseStatus(HttpStatusCode.InternalServerError);
        _recorder.EnqueueResponseStatus(HttpStatusCode.ServiceUnavailable);
        _recorder.EnqueueResponseStatus(HttpStatusCode.ServiceUnavailable);
        _recorder.EnqueueResponseStatus(HttpStatusCode.OK);

        await using var host = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder);
        using var client = host.CreateClient();

        var eventId = $"evt-retry-503-ok-{Guid.NewGuid():N}";
        await CreateCriticalEventAsync(client, eventId);

        var delivered = await WaitForAlertAsync(
            client,
            eventId,
            a => a.DeliveryStatus == AlertDeliveryStatus.SENT && a.Attempts == 3,
            TimeSpan.FromSeconds(60)
        );

        Assert.Equal(200, delivered.LastHttpStatus);
        Assert.Equal(3, _recorder.Calls.Count(c => c.Payload?.EventId == eventId));
    }

    [Fact]
    public async Task AlertDispatcher_WhenWebhookConsistentlyReturns503_StopsAtThreeAttemptsAndMarksFailed()
    {
        _recorder.SetResponseStatus(HttpStatusCode.ServiceUnavailable);

        await using var host = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder);
        using var client = host.CreateClient();

        var eventId = $"evt-retry-503-max-{Guid.NewGuid():N}";
        await CreateCriticalEventAsync(client, eventId);

        var failed = await WaitForAlertAsync(
            client,
            eventId,
            a => a.DeliveryStatus == AlertDeliveryStatus.FAILED && a.Attempts == 3,
            TimeSpan.FromSeconds(60)
        );

        Assert.Equal(503, failed.LastHttpStatus);

        await Task.Delay(2500);

        var afterCooldown = await GetSingleAlertAsync(client, eventId);
        Assert.Equal(AlertDeliveryStatus.FAILED, afterCooldown.DeliveryStatus);
        Assert.Equal(3, afterCooldown.Attempts);
        Assert.Equal(3, _recorder.Calls.Count(c => c.Payload?.EventId == eventId));
    }

    [Fact]
    public async Task AlertDispatcher_WhenWebhookReturns429Then200_RetriesAndMarksSent()
    {
        _recorder.SetResponseStatus(HttpStatusCode.InternalServerError);
        _recorder.EnqueueResponseStatus(HttpStatusCode.TooManyRequests);
        _recorder.EnqueueResponseStatus(HttpStatusCode.OK);

        await using var host = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder);
        using var client = host.CreateClient();

        var eventId = $"evt-retry-429-{Guid.NewGuid():N}";
        await CreateCriticalEventAsync(client, eventId);

        var delivered = await WaitForAlertAsync(
            client,
            eventId,
            a => a.DeliveryStatus == AlertDeliveryStatus.SENT && a.Attempts == 2,
            TimeSpan.FromSeconds(20)
        );

        Assert.Equal(200, delivered.LastHttpStatus);
        Assert.Equal(2, _recorder.Calls.Count(c => c.Payload?.EventId == eventId));
    }

    [Fact]
    public async Task AlertDispatcher_WhenWebhookTimesOutThenReturns200_RetriesAndMarksSent()
    {
        _recorder.SetResponseStatus(HttpStatusCode.InternalServerError);
        _recorder.EnqueueTimeout();
        _recorder.EnqueueResponseStatus(HttpStatusCode.OK);

        await using var host = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder);
        using var client = host.CreateClient();

        var eventId = $"evt-retry-timeout-{Guid.NewGuid():N}";
        await CreateCriticalEventAsync(client, eventId);

        var delivered = await WaitForAlertAsync(
            client,
            eventId,
            a => a.DeliveryStatus == AlertDeliveryStatus.SENT && a.Attempts == 2,
            TimeSpan.FromSeconds(20)
        );

        Assert.Equal(200, delivered.LastHttpStatus);
        Assert.Equal(2, _recorder.Calls.Count(c => c.Payload?.EventId == eventId));
    }

    [Fact]
    public async Task AlertDispatcher_WhenWebhookReturns400_DoesNotRetryAndMarksFailedImmediately()
    {
        _recorder.SetResponseStatus(HttpStatusCode.OK);
        _recorder.EnqueueResponseStatus(HttpStatusCode.BadRequest);

        await using var host = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder);
        using var client = host.CreateClient();

        var eventId = $"evt-no-retry-400-{Guid.NewGuid():N}";
        await CreateCriticalEventAsync(client, eventId);

        var failed = await WaitForAlertAsync(
            client,
            eventId,
            a => a.DeliveryStatus == AlertDeliveryStatus.FAILED && a.Attempts == 1,
            TimeSpan.FromSeconds(8)
        );

        Assert.Equal(400, failed.LastHttpStatus);

        await Task.Delay(2500);

        var afterWait = await GetSingleAlertAsync(client, eventId);
        Assert.Equal(AlertDeliveryStatus.FAILED, afterWait.DeliveryStatus);
        Assert.Equal(1, afterWait.Attempts);
        Assert.Equal(1, _recorder.Calls.Count(c => c.Payload?.EventId == eventId));
    }

    [Fact]
    public async Task AlertDispatcher_AfterBackendRestart_PicksUpPendingAlertFromDatabaseWithoutDuplicates()
    {
        var eventId = $"evt-restart-pending-{Guid.NewGuid():N}";
        var alertId = $"alt-restart-pending-{Guid.NewGuid():N}";

        await using (var db = _dbFixture.CreateDbContext())
        {
            db.Events.Add(new Event
            {
                EventId = eventId,
                MachineId = "cnc-03",
                Timestamp = DateTime.UtcNow,
                Severity = "CRITICAL",
                Code = "EMERGENCY_STOP",
                Message = "Persisted pending alert before restart",
                Status = "NEW"
            });

            db.Alerts.Add(new Alert
            {
                AlertId = alertId,
                EventId = eventId,
                MachineId = "cnc-03",
                RuleName = "ERROR_CRITICAL",
                Severity = "CRITICAL",
                TriggeredAt = DateTime.UtcNow,
                DeliveryStatus = "PENDING",
                Attempts = 0,
                LastHttpStatus = null
            });

            await db.SaveChangesAsync();
        }

        _recorder.SetResponseStatus(HttpStatusCode.OK);

        await using var restartedHost = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder);
        using var client = restartedHost.CreateClient();

        var delivered = await WaitForAlertAsync(
            client,
            eventId,
            a => a.DeliveryStatus == AlertDeliveryStatus.SENT && a.LastHttpStatus == 200,
            TimeSpan.FromSeconds(10)
        );

        Assert.Equal(alertId, delivered.AlertId);
        Assert.Equal(1, delivered.Attempts);
        Assert.Single(_recorder.Calls, c => c.Payload?.EventId == eventId);

        var allAlerts = await client.GetFromJsonAsync<List<AlertDto>>("/api/alerts", ApiTestFactory.JsonOptions);
        Assert.NotNull(allAlerts);
        Assert.Single(allAlerts, a => a.EventId == eventId);
    }

    [Fact]
    public async Task AlertDispatcher_AfterBackendRestart_ResumesRetryableAlertFromDatabaseWithoutDuplicates()
    {
        _recorder.SetResponseStatus(HttpStatusCode.ServiceUnavailable);
        var eventId = $"evt-restart-retry-{Guid.NewGuid():N}";

        await using (var firstHost = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder))
        {
            using var firstClient = firstHost.CreateClient();
            await CreateCriticalEventAsync(firstClient, eventId);

            await WaitForAlertAsync(
                firstClient,
                eventId,
                a => a.Attempts >= 1 && a.LastHttpStatus == 503,
                TimeSpan.FromSeconds(8)
            );
        }

        _recorder.SetResponseStatus(HttpStatusCode.OK);

        await using var secondHost = new RestartableBackendHost(_dbFixture.ConnectionString, _recorder);
        using var secondClient = secondHost.CreateClient();

        var resumed = await WaitForAlertAsync(
            secondClient,
            eventId,
            a => a.DeliveryStatus == AlertDeliveryStatus.SENT && a.LastHttpStatus == 200,
            TimeSpan.FromSeconds(20)
        );

        Assert.InRange(resumed.Attempts, 2, 3);
        var allAlerts = await secondClient.GetFromJsonAsync<List<AlertDto>>("/api/alerts", ApiTestFactory.JsonOptions);
        Assert.NotNull(allAlerts);
        Assert.Single(allAlerts, a => a.EventId == eventId);
    }

    private static async Task CreateCriticalEventAsync(HttpClient client, string eventId)
    {
        var response = await client.PostAsJsonAsync("/api/events", new
        {
            eventId,
            machineId = "cnc-03",
            timestamp = "2026-12-01T10:00:00Z",
            severity = "CRITICAL",
            code = "EMERGENCY_STOP",
            message = $"Critical event {eventId}"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private static async Task<AlertDto> GetSingleAlertAsync(HttpClient client, string eventId)
    {
        var alerts = await client.GetFromJsonAsync<List<AlertDto>>("/api/alerts", ApiTestFactory.JsonOptions);
        Assert.NotNull(alerts);
        return Assert.Single(alerts, a => a.EventId == eventId);
    }

    private static async Task<AlertDto> WaitForAlertAsync(
        HttpClient client,
        string eventId,
        Func<AlertDto, bool> predicate,
        TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow.Add(timeout);
        AlertDto? lastSeen = null;

        while (DateTime.UtcNow < deadline)
        {
            var alerts = await client.GetFromJsonAsync<List<AlertDto>>("/api/alerts", ApiTestFactory.JsonOptions);
            lastSeen = alerts?.FirstOrDefault(a => a.EventId == eventId);
            if (lastSeen is not null && predicate(lastSeen))
            {
                return lastSeen;
            }

            await Task.Delay(200);
        }

        Assert.Fail(
            $"Alert for {eventId} did not reach expected state within {timeout.TotalSeconds:F0}s. " +
            $"Last state: status={lastSeen?.DeliveryStatus}, attempts={lastSeen?.Attempts}, http={lastSeen?.LastHttpStatus}."
        );
        return null!;
    }
}
