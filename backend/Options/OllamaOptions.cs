namespace backend.Options;

public sealed class OllamaOptions
{
    public string Url { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "qwen3:8b";
    public int TimeoutSeconds { get; set; } = 180;
}
