
using backend.DTOs;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.Models;

namespace backend.Services;

public class AlertDispatcherService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AlertDispatcherService> _logger;

    private const int MaxAttempts = 3;

    private static readonly TimeSpan PollingInterval =
        TimeSpan.FromSeconds(2);

    // Rezerwacja chroni alert przed przejęciem przez inny dispatcher.
    // Po awarii procesu alert ponownie stanie się dostępny.
    private static readonly TimeSpan ClaimDuration =
        TimeSpan.FromMinutes(1);

    private static readonly TimeSpan[] RetryDelays =
    {
        TimeSpan.FromSeconds(5),
        TimeSpan.FromSeconds(30)
    };

    private static readonly JsonSerializerOptions WebhookJsonOptions =
        new(JsonSerializerDefaults.Web);

    public AlertDispatcherService(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        ILogger<AlertDispatcherService> logger)
    {
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation("Alert dispatcher started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingAlerts(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error while processing alerts.");
            }

            try
            {
                await Task.Delay(
                    PollingInterval,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("Alert dispatcher stopped.");
    }


private async Task ProcessPendingAlerts(
    CancellationToken stoppingToken)
{
    using var scope = _scopeFactory.CreateScope();

    var db = scope.ServiceProvider
        .GetRequiredService<AppDbContext>();

    var now = DateTime.UtcNow;

    // 1. Odzyskanie alertów, których rezerwacja wygasła,
    // ale wykorzystano już wszystkie dostępne próby.
    await db.Alerts
        .Where(a =>
            a.DeliveryStatus == "PROCESSING" &&
            a.ClaimedUntil != null &&
            a.ClaimedUntil <= now &&
            a.Attempts >= MaxAttempts)
        .ExecuteUpdateAsync(
            setters => setters
                .SetProperty(
                    a => a.DeliveryStatus,
                    "FAILED")
                .SetProperty(
                    a => a.ClaimedUntil,
                    (DateTime?)null)
                .SetProperty(
                    a => a.NextAttemptAt,
                    (DateTime?)null),
            stoppingToken);

    // 2. Pobranie alertów gotowych do wysłania.
    // Uwzględniamy również alerty PROCESSING,
    // których rezerwacja wygasła po awarii backendu.
    var alerts = await db.Alerts
        .AsNoTracking()
        .Where(a =>
            a.Attempts < MaxAttempts &&
            (
                a.DeliveryStatus == "PENDING" ||

                (
                    a.DeliveryStatus == "FAILED" &&
                    a.NextAttemptAt != null &&
                    a.NextAttemptAt <= now
                ) ||

                (
                    a.DeliveryStatus == "PROCESSING" &&
                    a.ClaimedUntil != null &&
                    a.ClaimedUntil <= now
                )
            ))
        .OrderBy(a => a.TriggeredAt)
        .Take(20)
        .ToListAsync(stoppingToken);

    foreach (var alert in alerts)
    {
        stoppingToken.ThrowIfCancellationRequested();

        var claimTime = DateTime.UtcNow;

        // 3. Atomowa rezerwacja alertu.
        // Tylko jeden dispatcher może przejąć alert.
        var claimed = await db.Alerts
            .Where(a =>
                a.AlertId == alert.AlertId &&
                a.Attempts < MaxAttempts &&
                (
                    a.DeliveryStatus == "PENDING" ||

                    (
                        a.DeliveryStatus == "FAILED" &&
                        a.NextAttemptAt != null &&
                        a.NextAttemptAt <= claimTime
                    ) ||

                    (
                        a.DeliveryStatus == "PROCESSING" &&
                        a.ClaimedUntil != null &&
                        a.ClaimedUntil <= claimTime
                    )
                ))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(
                        a => a.DeliveryStatus,
                        "PROCESSING")
                    .SetProperty(
                        a => a.Attempts,
                        a => a.Attempts + 1)
                    .SetProperty(
                        a => a.LastHttpStatus,
                        (int?)null)
                    .SetProperty(
                        a => a.NextAttemptAt,
                        (DateTime?)null)
                    .SetProperty(
                        a => a.ClaimedUntil,
                        claimTime.Add(ClaimDuration)),
                stoppingToken);

        // Inny dispatcher przejął alert.
        if (claimed == 0)
            continue;

        int attemptNumber = alert.Attempts + 1;

        await SendAlert(
            alert,
            db,
            attemptNumber,
            stoppingToken);
    }
}
    private async Task SendAlert(
        Alert alert,
        AppDbContext db,
        int attemptNumber,
        CancellationToken stoppingToken)
    {
        int? httpStatus = null;
        bool success = false;
        bool retryable = false;

        try
        {
            var client = _httpClientFactory
                .CreateClient("Webhook");

            var payload = new WebhookPayload
            {
                AlertId = alert.AlertId,
                EventId = alert.EventId,
                MachineId = alert.MachineId,
                RuleName = alert.RuleName,
                Severity = alert.Severity,
                TriggeredAt = new DateTimeOffset(
                    DateTime.SpecifyKind(
                        alert.TriggeredAt,
                        DateTimeKind.Utc))
            };

            using var response = await client.PostAsJsonAsync(
                "",
                payload,
                WebhookJsonOptions,
                stoppingToken);

            httpStatus = (int)response.StatusCode;

            success = response.IsSuccessStatusCode;

            // Ponawiamy wyłącznie HTTP 429 i 5xx.
            retryable =
                response.StatusCode == HttpStatusCode.TooManyRequests ||
                (int)response.StatusCode >= 500;

            _logger.LogInformation(
                "Webhook response for alert {AlertId}: HTTP {StatusCode}, attempt {Attempt}",
                alert.AlertId,
                httpStatus,
                attemptNumber);
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
            // Nie zapisujemy wyniku anulowanego żądania.
            // Rezerwacja wygaśnie i alert będzie można odzyskać.
            throw;
        }
        catch (OperationCanceledException ex)
        {
            // Timeout klienta HTTP.
            retryable = true;

            _logger.LogWarning(
                ex,
                "Webhook timeout for alert {AlertId}, attempt {Attempt}.",
                alert.AlertId,
                attemptNumber);
        }
        catch (HttpRequestException ex)
        {
            // Błąd połączenia z webhookiem.
            retryable = true;

            _logger.LogWarning(
                ex,
                "Webhook connection failed for alert {AlertId}, attempt {Attempt}.",
                alert.AlertId,
                attemptNumber);
        }

        bool shouldRetry =
            !success &&
            retryable &&
            attemptNumber < MaxAttempts;

        DateTime? nextAttemptAt = null;

        string deliveryStatus;

        if (success)
        {
            deliveryStatus = "SENT";
        }
        else if (shouldRetry)
        {
            deliveryStatus = "FAILED";

            var delay = RetryDelays[attemptNumber - 1];

            nextAttemptAt = DateTime.UtcNow.Add(delay);
        }
        else
        {
            deliveryStatus = "FAILED";
        }

        // Zapis wyniku dostawy w PostgreSQL.
// Zapis wyniku dostawy w PostgreSQL.
await db.Alerts
    .Where(a =>
        a.AlertId == alert.AlertId &&
        a.DeliveryStatus == "PROCESSING")
    .ExecuteUpdateAsync(
        setters => setters
            .SetProperty(
                a => a.DeliveryStatus,
                deliveryStatus)
            .SetProperty(
                a => a.LastHttpStatus,
                httpStatus)
            .SetProperty(
                a => a.NextAttemptAt,
                nextAttemptAt)
            .SetProperty(
                a => a.ClaimedUntil,
                (DateTime?)null),
        stoppingToken);

        if (success)
        {
            _logger.LogInformation(
                "Alert {AlertId} successfully delivered.",
                alert.AlertId);
        }
        else if (shouldRetry)
        {
            _logger.LogWarning(
                "Alert {AlertId} will be retried at {NextAttemptAt}. Attempt {Attempt}/{MaxAttempts}.",
                alert.AlertId,
                nextAttemptAt,
                attemptNumber,
                MaxAttempts);
        }
        else
        {
            _logger.LogError(
                "Alert {AlertId} delivery permanently failed. HTTP status: {StatusCode}, attempts: {Attempts}.",
                alert.AlertId,
                httpStatus,
                attemptNumber);
        }
    }
}
