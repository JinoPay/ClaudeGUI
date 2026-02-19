using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public class SessionService : ISessionService
{
    private static readonly string SessionsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "ClaudeGui", "sessions");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public event Action<ChatSession>? SessionSaved;

    public SessionService()
    {
        Directory.CreateDirectory(SessionsDirectory);
    }

    public async Task<List<ChatSession>> GetAllSessionsAsync()
    {
        var sessions = new List<ChatSession>();

        if (!Directory.Exists(SessionsDirectory))
            return sessions;

        foreach (var file in Directory.GetFiles(SessionsDirectory, "*.json"))
        {
            try
            {
                var json = await File.ReadAllTextAsync(file);
                var session = JsonSerializer.Deserialize<ChatSession>(json, JsonOptions);
                if (session != null)
                    sessions.Add(session);
            }
            catch
            {
                // Skip corrupted files
            }
        }

        return sessions.OrderByDescending(s => s.UpdatedAt).ToList();
    }

    public async Task<ChatSession> CreateSessionAsync(string? name = null, string? workingDirectory = null, string? workspaceId = null)
    {
        var session = new ChatSession
        {
            Name = name ?? "새 채팅",
            WorkingDirectory = workingDirectory,
            WorkspaceId = workspaceId
        };

        await SaveSessionAsync(session);
        return session;
    }

    public async Task<ChatSession?> GetSessionAsync(string sessionId)
    {
        var filePath = GetSessionFilePath(sessionId);

        if (!File.Exists(filePath))
            return null;

        try
        {
            var json = await File.ReadAllTextAsync(filePath);
            return JsonSerializer.Deserialize<ChatSession>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public async Task SaveSessionAsync(ChatSession session)
    {
        Directory.CreateDirectory(SessionsDirectory);
        var filePath = GetSessionFilePath(session.Id);
        var json = JsonSerializer.Serialize(session, JsonOptions);
        await File.WriteAllTextAsync(filePath, json);
        SessionSaved?.Invoke(session);
    }

    public Task DeleteSessionAsync(string sessionId)
    {
        var filePath = GetSessionFilePath(sessionId);

        if (File.Exists(filePath))
            File.Delete(filePath);

        return Task.CompletedTask;
    }

    public async Task<List<ChatSession>> GetSessionsByWorkspaceAsync(string? workspaceId)
    {
        var all = await GetAllSessionsAsync();
        return all.Where(s => s.WorkspaceId == workspaceId).ToList();
    }

    private static string GetSessionFilePath(string sessionId)
    {
        return Path.Combine(SessionsDirectory, $"{sessionId}.json");
    }
}
