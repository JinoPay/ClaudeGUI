namespace ClaudeGui.Models;

public class ClaudeProcessResult
{
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? SessionId { get; set; }
    public double? TotalCostUsd { get; set; }
    public long? DurationMs { get; set; }
}
