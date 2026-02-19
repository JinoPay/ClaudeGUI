using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public class ClaudeProcessService : IClaudeProcessService
{
    private readonly ISettingsService _settings;
    private Process? _currentProcess;
    private CancellationTokenSource? _processCts;

    public bool IsRunning => _currentProcess is { HasExited: false };

    public ClaudeProcessService(ISettingsService settings)
    {
        _settings = settings;
    }

    public async IAsyncEnumerable<ClaudeStreamEvent> SendPromptAsync(
        string prompt,
        string? sessionId = null,
        bool continueSession = false,
        string? workingDirectory = null,
        ClaudeProcessOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        _processCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var ct = _processCts.Token;

        var args = BuildArguments(prompt, sessionId, continueSession, options);

        var psi = new ProcessStartInfo
        {
            FileName = _settings.Current.ClaudeCliPath,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        _currentProcess = new Process { StartInfo = psi };

        bool started = false;
        string? startError = null;
        try
        {
            _currentProcess.Start();
            started = true;
        }
        catch (Exception ex)
        {
            startError = ex.Message;
        }

        if (!started)
        {
            yield return new ClaudeStreamEvent
            {
                Type = "result",
                IsError = true,
                ResultText = $"Claude CLI 실행 실패: {startError}"
            };
            yield break;
        }

        using var reader = _currentProcess.StandardOutput;

        while (!ct.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await reader.ReadLineAsync(ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (line is null)
                break;

            if (string.IsNullOrWhiteSpace(line))
                continue;

            ClaudeStreamEvent? evt;
            try
            {
                evt = JsonSerializer.Deserialize<ClaudeStreamEvent>(line);
            }
            catch (JsonException)
            {
                continue;
            }

            if (evt != null)
                yield return evt;
        }

        try
        {
            await _currentProcess.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            // Expected on cancel
        }

        _currentProcess = null;
    }

    public void CancelCurrentProcess()
    {
        _processCts?.Cancel();
        if (_currentProcess is { HasExited: false })
        {
            try
            {
                _currentProcess.Kill(entireProcessTree: true);
            }
            catch
            {
                // Process may have already exited
            }

            _currentProcess = null;
        }
    }

    private string BuildArguments(string prompt, string? sessionId, bool continueSession, ClaudeProcessOptions? options = null)
    {
        var sb = new StringBuilder();

        // Escape the prompt for command line
        var escapedPrompt = prompt.Replace("\\", "\\\\").Replace("\"", "\\\"");
        sb.Append($"-p \"{escapedPrompt}\"");
        sb.Append(" --output-format stream-json");
        sb.Append(" --verbose");
        sb.Append(" --include-partial-messages");

        if (continueSession)
        {
            sb.Append(" --continue");
        }
        else if (sessionId != null)
        {
            sb.Append($" --resume \"{sessionId}\"");
        }

        var s = _settings.Current;

        var model = options?.ModelOverride ?? s.Model;
        if (!string.IsNullOrEmpty(model))
            sb.Append($" --model {model}");

        if (s.AllowedTools.Count > 0)
            sb.Append($" --allowedTools \"{string.Join(",", s.AllowedTools)}\"");

        var permMode = options?.PermissionModeOverride ?? s.PermissionMode;
        if (!string.IsNullOrEmpty(permMode) && permMode != "default")
            sb.Append($" --permission-mode {permMode}");

        if (!string.IsNullOrEmpty(s.AppendSystemPrompt))
        {
            var escapedSysPrompt = s.AppendSystemPrompt.Replace("\\", "\\\\").Replace("\"", "\\\"");
            sb.Append($" --append-system-prompt \"{escapedSysPrompt}\"");
        }

        if (s.MaxTurns.HasValue)
            sb.Append($" --max-turns {s.MaxTurns.Value}");

        return sb.ToString();
    }
}
