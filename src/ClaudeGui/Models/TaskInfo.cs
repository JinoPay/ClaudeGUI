using System.Collections.Generic;

namespace ClaudeGui.Models;

public enum TaskStatus
{
    Running,
    Completed,
    Error
}

/// <summary>
/// Represents a Task (sub-agent) tool invocation from Claude.
/// </summary>
public class TaskInfo
{
    public string ToolUseId { get; set; } = string.Empty;
    public string SubagentType { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Prompt { get; set; } = string.Empty;
    public TaskStatus Status { get; set; } = TaskStatus.Running;
    public string Content { get; set; } = string.Empty;
    public List<ToolUseInfo> InnerToolUsages { get; set; } = new();
    public string? Result { get; set; }
}
