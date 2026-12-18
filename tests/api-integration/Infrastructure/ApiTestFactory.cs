using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using backend.Data;
using backend.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Testcontainers.PostgreSql;
using Xunit;

namespace ApiIntegrationTests.Infrastructure;

public sealed class ApiTestFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer? _postgres;
    private readonly string? _sharedConnectionString;

    public ApiTestFactory()
    {
        _postgres = new PostgreSqlBuilder("postgres:16-alpine").Build();
    }

    private ApiTestFactory(string sharedConnectionString)
    {
        _sharedConnectionString = sharedConnectionString;
    }

    public static ApiTestFactory ForConnectionString(string connectionString) => new(connectionString);

    public string ConnectionString => _sharedConnectionString ?? _postgres!.GetConnectionString();

    public static JsonSerializerOptions JsonOptions { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters =
        {
            new JsonStringEnumConverter(allowIntegerValues: false)
        }
    };

    public WebhookRecorder WebhookRecorder { get; } = new();
    internal AiStubHandler AiStub { get; } = new();
    internal OllamaStubHandler OllamaStub { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(l => l.AddFilter("Microsoft.EntityFrameworkCore.Database.Command", LogLevel.Warning));
        builder.UseSetting("ConnectionStrings:DefaultConnection", ConnectionString);
        builder.UseSetting("Webhook:Url", "http://127.0.0.1/webhook");
        builder.UseSetting("Ai:Endpoint", "http://ai-stub.test/report");
        builder.UseSetting("Ai:Model", "test-model");
        builder.UseSetting("Ai:ApiKey", "test-key");
        builder.UseSetting("Ollama:Url", "http://ollama-stub.test/");
        builder.UseSetting("Ollama:Model", "test-model");
        builder.UseSetting("Ollama:TimeoutSeconds", "1");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options =>
                options.UseNpgsql(ConnectionString));

            services.AddHttpClient("Webhook")
                .ConfigurePrimaryHttpMessageHandler(() => new RecordingWebhookHandler(WebhookRecorder));

            services.AddHttpClient<AiReportsService>()
                .ConfigurePrimaryHttpMessageHandler(() => AiStub);

            services.AddHttpClient<OllamaChatService>()
                .ConfigurePrimaryHttpMessageHandler(() => OllamaStub);
        });
    }

    public async Task InitializeAsync()
    {
        if (_postgres is not null)
            await _postgres.StartAsync();

        // Migracja przed startem hosta zapobiega wyścigowi pierwszego ticka AlertDispatcherService.
        var dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var db = new AppDbContext(dbOptions);
        await db.Database.MigrateAsync();
    }

    public async Task ResetStateAsync()
    {
        WebhookRecorder.SetResponseStatus(HttpStatusCode.OK);
        WebhookRecorder.Clear();
        OllamaStub.Reset();
        AiStub.SetResponse("""
            {"summary":"The warning rate increased across consecutive windows.","hypotheses":["A gradual mechanical degradation may be occurring."],"recommendedChecks":["Inspect vibration sensor readings."],"dataLimitations":[]}
            """);
        AiStub.SetStatusCode(HttpStatusCode.OK);

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.ExecuteSqlRawAsync("DELETE FROM early_warning_reports; DELETE FROM early_warning_episodes; DELETE FROM alerts; DELETE FROM events;");
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        if (_postgres is not null)
            await _postgres.DisposeAsync();
    }
}
