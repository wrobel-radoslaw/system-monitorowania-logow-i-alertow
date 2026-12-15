namespace backend.DTOs;

public sealed record EarlyWarningReportDto(
    string EpisodeId,
    int Version,
    string Status,
    string? Summary,
    IReadOnlyList<string> Hypotheses,
    IReadOnlyList<string> RecommendedChecks,
    IReadOnlyList<string> DataLimitations,
    DateTime CreatedAt,
    string? ErrorMessage);
