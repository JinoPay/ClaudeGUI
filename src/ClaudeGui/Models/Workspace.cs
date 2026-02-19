using System;

namespace ClaudeGui.Models;

public class Workspace
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = string.Empty;
    public string RootPath { get; set; } = string.Empty;
    public string? ParentWorkspaceId { get; set; }
    public string? GitBranch { get; set; }
    public string? WorktreePath { get; set; }
    public WorkspaceType Type { get; set; } = WorkspaceType.Normal;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public bool IsGitRepo { get; set; }
}

public enum WorkspaceType
{
    Normal,
    GitWorktree,
    CopyWorktree
}
