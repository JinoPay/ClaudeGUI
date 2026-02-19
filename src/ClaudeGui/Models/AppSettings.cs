using System.Collections.Generic;

namespace ClaudeGui.Models;

public class AppSettings
{
    public string Model { get; set; } = "sonnet";
    public string PermissionMode { get; set; } = "default";
    public List<string> AllowedTools { get; set; } = new() { "Read", "Edit", "Bash" };
    public string? AppendSystemPrompt { get; set; }
    public bool VerboseOutput { get; set; } = true;
    public string ThemeVariant { get; set; } = "Default";
    public string ClaudeCliPath { get; set; } = "claude";
    public int? MaxTurns { get; set; }
    public double? MaxBudgetUsd { get; set; }
    public string Language { get; set; } = "ko";
    public string? LastActiveWorkspaceId { get; set; }
    /// <summary>
    /// Base path for creating git worktrees.
    /// If null, uses the default pattern: {parent-dir}/{repo-name}-{branch-name}
    /// If set, uses: {WorktreeBasePath}/{repo-name}-{branch-name}
    /// </summary>
    public string? WorktreeBasePath { get; set; }
}
