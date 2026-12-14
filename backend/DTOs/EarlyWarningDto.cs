namespace backend.DTOs;

public sealed record EarlyWarningDto(
    string EpisodeId,
    string MachineId,
    string Status,
    DateTime StartedAt,
    DateTime DetectedAt,
    DateTime LastUpdatedAt,
    DateTime? EndedAt,
    decimal? BaselineWarnAverage,
    decimal? Threshold,
    int CurrentWarnCount,
    int WindowSeconds,
    int BaselineWindowCount,
    int RequiredConsecutiveWindows,
    string RuleVersion,
    string WarningReason,
    IReadOnlyList<string> SourceEventIds,
    IReadOnlyList<EarlyWarningWindowDto> Windows);

public sealed record EarlyWarningWindowDto(
    DateTime WindowStart,
    DateTime WindowEnd,
    int WarnCount,
    IReadOnlyList<string> EventIds);
