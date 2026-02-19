namespace ClaudeGui.Models;

public class WorktreeModeItem
{
    public string DisplayName { get; set; } = string.Empty;
    public string? WorktreePath { get; set; }
    public string? WorkspaceId { get; set; }
    public bool IsNormalMode { get; set; }
    public bool IsNewWorktreeOption { get; set; }

    public override string ToString() => DisplayName;
}
