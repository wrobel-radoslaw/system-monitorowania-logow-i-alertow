
namespace backend.Models;

public class EarlyWarningEpisode
{
    public string EpisodeId { get; set; } = Guid.NewGuid().ToString("D");

    public string MachineId { get; set; } = string.Empty;

    public string Status { get; set; } = "OPEN";

    public DateTime StartedAt { get; set; }

    public DateTime DetectedAt { get; set; }

    public DateTime LastUpdatedAt { get; set; }

    public DateTime? EndedAt { get; set; }

    // Średnia liczba WARN z pięciu okien baseline.
    public decimal? BaselineWarnAverage { get; set; }

    // Zamrożony próg wykrywania degradacji.
    public decimal? Threshold { get; set; }

    // Liczba WARN w ostatnim potwierdzającym oknie.
    public int CurrentWarnCount { get; set; }

    // Parametry reguły użytej do wykrycia epizodu.
    public int WindowSeconds { get; set; } = 60;

    public int BaselineWindowCount { get; set; } = 5;

    public int RequiredConsecutiveWindows { get; set; } = 2;

    public string RuleVersion { get; set; } = "1.0";

    public string WarningReason { get; set; } = string.Empty;

    // Identyfikatory zdarzeń WARN z okien potwierdzających degradację.
    public List<string> SourceEventIds { get; set; } = new();

    // Migawki liczb WARN i źródeł dla wykresu osi czasu.
    public string WindowMetricsJson { get; set; } = "[]";
}
