using System;
using System.Collections.Generic;

namespace ClaudeGui.Models;

public class ChatSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string Name { get; set; } = "새 채팅";
    public string? ClaudeSessionId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public List<ChatMessage> Messages { get; set; } = new();
    public string? WorkingDirectory { get; set; }
    public string? ModelOverride { get; set; }
    public string? PermissionModeOverride { get; set; }
    public string WorkspaceId { get; set; } = string.Empty;
    public bool IsArchived { get; set; }
}
