using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public interface ISessionService
{
    event Action<ChatSession>? SessionSaved;
    Task<List<ChatSession>> GetAllSessionsAsync();
    Task<ChatSession> CreateSessionAsync(string? name = null, string? workingDirectory = null, string? workspaceId = null);
    Task<ChatSession?> GetSessionAsync(string sessionId);
    Task SaveSessionAsync(ChatSession session);
    Task DeleteSessionAsync(string sessionId);
    Task<List<ChatSession>> GetSessionsByWorkspaceAsync(string? workspaceId);
}
