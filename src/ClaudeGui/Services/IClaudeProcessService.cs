using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public interface IClaudeProcessService
{
    IAsyncEnumerable<ClaudeStreamEvent> SendPromptAsync(
        string prompt,
        string? sessionId = null,
        bool continueSession = false,
        string? workingDirectory = null,
        ClaudeProcessOptions? options = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a one-shot prompt without session management.
    /// Returns the full text response. Uses an independent process (safe to call concurrently).
    /// </summary>
    Task<string?> SendOneShotPromptAsync(
        string prompt,
        string? workingDirectory = null,
        string? model = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Send a JSON message to the CLI process via stdin (stream-json input format).
    /// Used for responding to AskUserQuestion and tool permission requests.
    /// </summary>
    Task SendStdinMessageAsync(string jsonLine);

    void CancelCurrentProcess();

    bool IsRunning { get; }
}
