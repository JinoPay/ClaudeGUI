using System.Collections.Generic;

namespace ClaudeGui.Models;

/// <summary>
/// Represents a question from Claude's AskUserQuestion tool.
/// </summary>
public class AskUserQuestionData
{
    public List<UserQuestion> Questions { get; set; } = new();
}

public class UserQuestion
{
    public string Question { get; set; } = string.Empty;
    public string Header { get; set; } = string.Empty;
    public List<UserQuestionOption> Options { get; set; } = new();
    public bool MultiSelect { get; set; }
}

public class UserQuestionOption
{
    public string Label { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

/// <summary>
/// Represents a permission/tool approval request from Claude CLI.
/// </summary>
public class ToolPermissionRequest
{
    public string ToolUseId { get; set; } = string.Empty;
    public string ToolName { get; set; } = string.Empty;
    public string Input { get; set; } = string.Empty;
}
