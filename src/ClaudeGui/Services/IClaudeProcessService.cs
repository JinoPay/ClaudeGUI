using System.Collections.Generic;
using System.Threading;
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

    void CancelCurrentProcess();

    bool IsRunning { get; }
}
