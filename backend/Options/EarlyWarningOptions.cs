namespace backend.Options;

public sealed class EarlyWarningOptions
{
    public int WindowSeconds { get; set; } = 60;
    public int BaselineWindowCount { get; set; } = 5;
    public int RequiredConsecutiveWindows { get; set; } = 2;
    public decimal ThresholdAdditive { get; set; } = 2m;
    public decimal ThresholdMultiplier { get; set; } = 1.5m;
    public string RuleVersion { get; set; } = "1.0";
}
