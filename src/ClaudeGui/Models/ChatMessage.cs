using System;
using System.Collections.Generic;

namespace ClaudeGui.Models;

public enum MessageRole
{
    User,
    Assistant,
    System
}

public class ToolUseInfo
{
    public string ToolName { get; set; } = string.Empty;
    public string? ToolUseId { get; set; }
    public string Input { get; set; } = string.Empty;
    public string? Output { get; set; }
}

public class ChatMessage
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public MessageRole Role { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public bool IsStreaming { get; set; }
    public List<ToolUseInfo> ToolUsages { get; set; } = new();
    public double? CostUsd { get; set; }
}
