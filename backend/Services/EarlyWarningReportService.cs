using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using backend.Data;
using backend.DTOs;
using backend.Models;

namespace backend.Services;

public sealed class EarlyWarningReportService(
    AppDbContext db,
    AiReportsService ai,
    EarlyWarningReportQueue queue,
    ILogger<EarlyWarningReportService> logger)
{
    public async Task CreateNextVersionAsync(EarlyWarningEpisode episode, CancellationToken cancellationToken)
    {
        var version = (await db.EarlyWarningReports.Where(r => r.EpisodeId == episode.EpisodeId)
            .Select(r => (int?)r.Version).MaxAsync(CancellationToken.None) ?? 0) + 1;
        var report = new EarlyWarningReport
        {
            EpisodeId = episode.EpisodeId,
            Version = version,
            Status = ai.IsConfigured ? "GENERATION_PENDING" : "UNAVAILABLE",
            CreatedAt = DateTime.UtcNow,
            EvidenceJson = JsonSerializer.Serialize(CreateEvidence(episode), JsonOptions),
            DataLimitations = episode.Status == "INSUFFICIENT_DATA"
                ? ["Insufficient complete normal-operation history; degradation is not confirmed."]
                : new List<string>()
        };
        db.EarlyWarningReports.Add(report);
        await db.SaveChangesAsync(CancellationToken.None);

        if (ai.IsConfigured)
            queue.Enqueue(report.ReportId);
    }

    public async Task GeneratePendingAsync(string reportId, CancellationToken cancellationToken)
    {
        var report = await db.EarlyWarningReports
            .FirstOrDefaultAsync(r => r.ReportId == reportId, cancellationToken);
        if (report is null || (report.Status != "GENERATION_PENDING" && report.Status != "GENERATING")) return;

        var episode = await db.EarlyWarningEpisodes
            .FirstOrDefaultAsync(e => e.EpisodeId == report.EpisodeId, cancellationToken);
        if (episode is null)
        {
            report.Status = "GENERATION_FAILED";
            report.ErrorMessage = "Episode for report was not found.";
            await db.SaveChangesAsync(CancellationToken.None);
            return;
        }

        report.Status = "GENERATING";
        await db.SaveChangesAsync(CancellationToken.None);

        try
        {
            var evidence = JsonDocument.Parse(report.EvidenceJson);
            using (evidence)
            {
                var content = await ai.GenerateAsync(evidence.RootElement, cancellationToken);
                report.Summary = content.Summary;
                report.Hypotheses = content.Hypotheses;
                report.RecommendedChecks = content.RecommendedChecks;
                report.DataLimitations = content.DataLimitations;
                if (episode.Status == "INSUFFICIENT_DATA")
                {
                    const string limitation = "Insufficient complete normal-operation history; degradation is not confirmed.";
                    report.Summary = $"Insufficient data to confirm degradation. {report.Summary}";
                    report.Hypotheses = report.Hypotheses
                        .Select(hypothesis => hypothesis.StartsWith("Unconfirmed hypothesis:", StringComparison.OrdinalIgnoreCase)
                            ? hypothesis
                            : $"Unconfirmed hypothesis: {hypothesis}")
                        .ToList();
                    if (!report.DataLimitations.Contains(limitation, StringComparer.Ordinal))
                        report.DataLimitations.Add(limitation);
                }
                report.Status = "READY";
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Leave GENERATING so the next process start can safely resume the pending report.
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "AI report generation failed for episode {EpisodeId}, version {Version}", episode.EpisodeId, report.Version);
            report.Status = "GENERATION_FAILED";
            var message = ex is OperationCanceledException
                ? "AI provider timed out before returning a response."
                : ex.Message;
            report.ErrorMessage = message.Length > 1000 ? message[..1000] : message;
        }

        // Persist a terminal status even if the request was cancelled while waiting on the provider.
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private static object CreateEvidence(EarlyWarningEpisode episode)
    {
        var windows = JsonDocument.Parse(episode.WindowMetricsJson);
        using (windows)
        {
            var allWindows = windows.RootElement.EnumerateArray().ToList();
            var selectedIds = new HashSet<string>(StringComparer.Ordinal);
            var selectedWindows = new List<object>();
            foreach (var window in allWindows.TakeLast(20))
            {
                var ids = new List<string>();
                foreach (var item in window.GetProperty("eventIds").EnumerateArray())
                {
                    var id = item.GetString();
                    if (string.IsNullOrWhiteSpace(id) || id.Length > 256 || selectedIds.Count >= 200)
                        continue;

                    if (selectedIds.Add(id)) ids.Add(id);
                }

                selectedWindows.Add(new
                {
                    windowStart = window.GetProperty("windowStart").GetDateTime(),
                    windowEnd = window.GetProperty("windowEnd").GetDateTime(),
                    warnCount = window.GetProperty("warnCount").GetInt32(),
                    eventIds = ids
                });
            }
            return new
            {
                episodeId = episode.EpisodeId,
                machineId = episode.MachineId,
                status = episode.Status,
                startedAt = episode.StartedAt,
                detectedAt = episode.DetectedAt,
                lastUpdatedAt = episode.LastUpdatedAt,
                baselineWarnAverage = episode.BaselineWarnAverage,
                threshold = episode.Threshold,
                currentWarnCount = episode.CurrentWarnCount,
                windowSeconds = episode.WindowSeconds,
                baselineWindowCount = episode.BaselineWindowCount,
                requiredConsecutiveWindows = episode.RequiredConsecutiveWindows,
                ruleVersion = episode.RuleVersion,
                warningReason = episode.WarningReason,
                sourceEventIds = selectedIds,
                windows = selectedWindows
            };
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static EarlyWarningReportDto ToDto(EarlyWarningReport report) => new(
        report.EpisodeId,
        report.Version,
        report.Status,
        report.Summary,
        report.Hypotheses,
        report.RecommendedChecks,
        report.DataLimitations,
        DateTime.SpecifyKind(report.CreatedAt, DateTimeKind.Utc),
        report.ErrorMessage);
}
