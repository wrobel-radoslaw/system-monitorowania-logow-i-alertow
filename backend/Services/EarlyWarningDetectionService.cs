using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using backend.Data;
using backend.Models;
using backend.Options;

namespace backend.Services;

public sealed class EarlyWarningDetectionService(
    AppDbContext db,
    IOptions<EarlyWarningOptions> options,
    EarlyWarningReportService reportService,
    ILogger<EarlyWarningDetectionService> logger)
{
    private readonly EarlyWarningOptions _options = options.Value;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task ProcessEventAsync(Event incoming, CancellationToken cancellationToken)
    {
        var all = await db.Events.AsNoTracking()
            .Where(e => e.MachineId == incoming.MachineId)
            .OrderBy(e => e.Timestamp)
            .ToListAsync(cancellationToken);

        if (all.Count == 0) return;

        var latestWindow = FloorToWindow(all[^1].Timestamp, _options.WindowSeconds);
        var windowLength = TimeSpan.FromSeconds(_options.WindowSeconds);
        var openEpisode = await db.EarlyWarningEpisodes
            .FirstOrDefaultAsync(e => e.MachineId == incoming.MachineId && e.Status == "OPEN", cancellationToken);

        // Keep an unconfirmed assessment as the identity of this degradation candidate.
        // If later events provide enough normal history, promote this row instead of
        // creating a second episode for the same machine.
        var existingAssessment = await db.EarlyWarningEpisodes
            .FirstOrDefaultAsync(e => e.MachineId == incoming.MachineId && e.Status == "INSUFFICIENT_DATA", cancellationToken);

        if (openEpisode is not null)
        {
            if (await UpdateEpisodeAsync(openEpisode, all, latestWindow, windowLength, cancellationToken))
                await reportService.CreateNextVersionAsync(openEpisode, cancellationToken);
            return;
        }

        // The current window is incomplete. Evaluate only the required latest complete windows.
        var firstCurrent = latestWindow - TimeSpan.FromTicks(windowLength.Ticks * _options.RequiredConsecutiveWindows);
        var baselineStart = firstCurrent - TimeSpan.FromTicks(windowLength.Ticks * _options.BaselineWindowCount);
        var firstObservedWindow = FloorToWindow(all[0].Timestamp, _options.WindowSeconds);
        var counts = CountWarnings(all, baselineStart, latestWindow, windowLength);
        var currentCounts = Enumerable.Range(0, _options.RequiredConsecutiveWindows)
            .Select(i => counts.GetValueOrDefault(firstCurrent + TimeSpan.FromTicks(windowLength.Ticks * i)))
            .ToArray();

        var baselineCounts = Enumerable.Range(0, _options.BaselineWindowCount)
            .Select(i => counts.GetValueOrDefault(baselineStart + TimeSpan.FromTicks(windowLength.Ticks * i)))
            .ToArray();

        // Baseline windows must be fully within the observed time range and must not contain a known failure.
        // A complete quiet window is valid baseline data with a WARN count of zero.
        var baselineIsUsable = baselineStart >= firstObservedWindow;
        for (var i = 0; i < _options.BaselineWindowCount; i++)
        {
            var start = baselineStart + TimeSpan.FromTicks(windowLength.Ticks * i);
            var windowEvents = all.Where(e => e.Timestamp >= start && e.Timestamp < start + windowLength).ToList();
            var hasFailure = windowEvents.Any(e =>
                (e.Severity == "ERROR" || e.Severity == "CRITICAL"));
            if (hasFailure) baselineIsUsable = false;
        }

        if (!baselineIsUsable)
        {
            // Wait until there is enough elapsed history to assess the gap, and require repeated
            // WARN activity in both current windows so a single isolated warning cannot create it.
            var minimumObservationSpan = TimeSpan.FromTicks(windowLength.Ticks *
                (_options.BaselineWindowCount + _options.RequiredConsecutiveWindows - 1));
            if (latestWindow - firstObservedWindow < minimumObservationSpan || currentCounts.Any(count => count < 2))
                return;

            // Repeated WARN activity can be surfaced for review, but missing history must never
            // produce a confirmed episode or a fabricated baseline/threshold.
            if (currentCounts.All(count => count > 0))
            {
                if (existingAssessment is not null)
                {
                    if (await UpdateEpisodeAsync(existingAssessment, all, latestWindow, windowLength, cancellationToken))
                        await reportService.CreateNextVersionAsync(existingAssessment, cancellationToken);
                }
                else
                {
                    var evidenceStart = baselineStart < firstObservedWindow ? firstObservedWindow : baselineStart;
                    var insufficientEvidence = BuildEvidence(all, evidenceStart, latestWindow, windowLength);
                    var assessmentSourceIds = insufficientEvidence.Where(x => x.WindowStart >= firstCurrent && x.WarnCount > 0)
                        .SelectMany(x => x.EventIds).Distinct().ToList();
                    var assessment = new EarlyWarningEpisode
                    {
                        MachineId = incoming.MachineId,
                        Status = "INSUFFICIENT_DATA",
                        StartedAt = firstCurrent,
                        DetectedAt = latestWindow,
                        LastUpdatedAt = latestWindow,
                        BaselineWarnAverage = null,
                        Threshold = null,
                        CurrentWarnCount = currentCounts[^1],
                        WindowSeconds = _options.WindowSeconds,
                        BaselineWindowCount = _options.BaselineWindowCount,
                        RequiredConsecutiveWindows = _options.RequiredConsecutiveWindows,
                        RuleVersion = _options.RuleVersion,
                        WarningReason = "Repeated WARN activity was observed. Degradation is not confirmed because normal-operation history is insufficient.",
                        SourceEventIds = assessmentSourceIds,
                        WindowMetricsJson = JsonSerializer.Serialize(insufficientEvidence, JsonOptions)
                    };
                    db.EarlyWarningEpisodes.Add(assessment);
                    await db.SaveChangesAsync(cancellationToken);
                    await reportService.CreateNextVersionAsync(assessment, cancellationToken);
                }
            }
            return;
        }

        var baseline = baselineCounts.Average(x => (decimal)x);
        var threshold = Math.Max(baseline + _options.ThresholdAdditive, baseline * _options.ThresholdMultiplier);

        if (currentCounts.Any(x => x <= threshold)) return;

        var evidence = BuildEvidence(all, baselineStart, latestWindow, windowLength);
        var sourceIds = evidence.Where(x => x.WindowStart >= firstCurrent && x.WarnCount > 0)
            .SelectMany(x => x.EventIds).Distinct().ToList();
        if (existingAssessment is not null)
        {
            existingAssessment.Status = "OPEN";
            existingAssessment.StartedAt = firstCurrent;
            existingAssessment.DetectedAt = latestWindow;
            existingAssessment.LastUpdatedAt = latestWindow;
            existingAssessment.BaselineWarnAverage = baseline;
            existingAssessment.Threshold = threshold;
            existingAssessment.CurrentWarnCount = currentCounts[^1];
            existingAssessment.WindowSeconds = _options.WindowSeconds;
            existingAssessment.BaselineWindowCount = _options.BaselineWindowCount;
            existingAssessment.RequiredConsecutiveWindows = _options.RequiredConsecutiveWindows;
            existingAssessment.RuleVersion = _options.RuleVersion;
            existingAssessment.WarningReason = $"WARN count exceeded frozen threshold {threshold:0.###} in {_options.RequiredConsecutiveWindows} consecutive complete windows. Baseline history became available after an earlier unconfirmed assessment.";
            existingAssessment.SourceEventIds = sourceIds;
            existingAssessment.WindowMetricsJson = JsonSerializer.Serialize(evidence, JsonOptions);
            await db.SaveChangesAsync(cancellationToken);
            await reportService.CreateNextVersionAsync(existingAssessment, cancellationToken);
            logger.LogInformation("Promoted early warning assessment {EpisodeId} for machine {MachineId}", existingAssessment.EpisodeId, existingAssessment.MachineId);
            return;
        }

        var now = latestWindow;
        var episode = new EarlyWarningEpisode
        {
            MachineId = incoming.MachineId,
            Status = "OPEN",
            StartedAt = firstCurrent,
            DetectedAt = latestWindow,
            LastUpdatedAt = now,
            BaselineWarnAverage = baseline,
            Threshold = threshold,
            CurrentWarnCount = currentCounts[^1],
            WindowSeconds = _options.WindowSeconds,
            BaselineWindowCount = _options.BaselineWindowCount,
            RequiredConsecutiveWindows = _options.RequiredConsecutiveWindows,
            RuleVersion = _options.RuleVersion,
            WarningReason = $"WARN count exceeded frozen threshold {threshold:0.###} in {_options.RequiredConsecutiveWindows} consecutive complete windows.",
            SourceEventIds = sourceIds,
            WindowMetricsJson = JsonSerializer.Serialize(evidence, JsonOptions)
        };

        db.EarlyWarningEpisodes.Add(episode);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Opened early warning episode {EpisodeId} for machine {MachineId}", episode.EpisodeId, episode.MachineId);
        await reportService.CreateNextVersionAsync(episode, cancellationToken);
    }

    private async Task<bool> UpdateEpisodeAsync(EarlyWarningEpisode episode, List<Event> events, DateTime latestWindow,
        TimeSpan windowLength, CancellationToken cancellationToken)
    {
        var evidence = JsonSerializer.Deserialize<List<WindowEvidence>>(episode.WindowMetricsJson, JsonOptions) ?? new();
        var next = evidence.Count == 0 ? episode.StartedAt : evidence.Max(x => x.WindowEnd);
        var completeUntil = latestWindow;
        if (next >= completeUntil) return false;

        var newEvidence = BuildEvidence(events, next, completeUntil, windowLength);
        if (newEvidence.Count == 0) return false;
        evidence.AddRange(newEvidence);
        episode.WindowMetricsJson = JsonSerializer.Serialize(evidence, JsonOptions);
        episode.SourceEventIds = evidence.Where(x => x.WindowStart >= episode.StartedAt)
            .SelectMany(x => x.EventIds).Distinct().ToList();
        episode.CurrentWarnCount = newEvidence[^1].WarnCount;
        episode.LastUpdatedAt = newEvidence[^1].WindowEnd;
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static Dictionary<DateTime, int> CountWarnings(List<Event> events, DateTime from, DateTime to, TimeSpan window)
    {
        var counts = new Dictionary<DateTime, int>();
        foreach (var ev in events.Where(e => e.Severity == "WARN" && e.Timestamp >= from && e.Timestamp < to))
        {
            var start = FloorToWindow(ev.Timestamp, (int)window.TotalSeconds);
            counts[start] = counts.GetValueOrDefault(start) + 1;
        }
        return counts;
    }

    private static List<WindowEvidence> BuildEvidence(List<Event> events, DateTime from, DateTime to, TimeSpan window)
    {
        var evidence = new List<WindowEvidence>();
        for (var start = from; start < to; start += window)
        {
            var end = start + window;
            var warnings = events.Where(e => e.Severity == "WARN" && e.Timestamp >= start && e.Timestamp < end).ToList();
            evidence.Add(new WindowEvidence(start, end, warnings.Count, warnings.Select(e => e.EventId).ToList()));
        }
        return evidence;
    }

    private static DateTime FloorToWindow(DateTime timestamp, int seconds)
    {
        var utc = DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
        var ticks = TimeSpan.TicksPerSecond * (long)seconds;
        return new DateTime(utc.Ticks / ticks * ticks, DateTimeKind.Utc);
    }

    private sealed record WindowEvidence(DateTime WindowStart, DateTime WindowEnd, int WarnCount, List<string> EventIds);
}
