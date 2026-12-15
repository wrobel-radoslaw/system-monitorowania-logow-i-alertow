using Microsoft.EntityFrameworkCore;
using backend.Data;

namespace backend.Services;

public sealed class AiReportWorker(
    EarlyWarningReportQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<AiReportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeuePendingReportsAsync(stoppingToken);

        await foreach (var reportId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<EarlyWarningReportService>();
                await service.GeneratePendingAsync(reportId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Background generation failed for report {ReportId}", reportId);
            }
        }
    }

    private async Task RequeuePendingReportsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var recoverableIds = await db.EarlyWarningReports.AsNoTracking()
            .Where(r => r.Status == "GENERATION_PENDING" || r.Status == "GENERATING")
            .Select(r => r.ReportId)
            .ToListAsync(cancellationToken);

        foreach (var reportId in recoverableIds)
            queue.Enqueue(reportId);
    }
}
