namespace backend.Models;

public class EarlyWarningReport
{
    public string ReportId { get; set; } = Guid.NewGuid().ToString("D");
    public string EpisodeId { get; set; } = string.Empty;
    public int Version { get; set; }
    public string Status { get; set; } = "GENERATION_PENDING";
    public string EvidenceJson { get; set; } = "{}";
    public string? Summary { get; set; }
    public List<string> Hypotheses { get; set; } = new();
    public List<string> RecommendedChecks { get; set; } = new();
    public List<string> DataLimitations { get; set; } = new();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? ErrorMessage { get; set; }
}
