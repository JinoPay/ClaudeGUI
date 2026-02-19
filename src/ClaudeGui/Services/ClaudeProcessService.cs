using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ClaudeGui.Models;

namespace ClaudeGui.Services;

public class ClaudeProcessService : IClaudeProcessService, IDisposable
{
    private readonly ISettingsService _settings;
    private readonly IDiagnosticLogger _logger;
    private Process? _currentProcess;
    private StreamWriter? _stdinWriter;
    private readonly SemaphoreSlim _stdinLock = new(1, 1);
    private CancellationTokenSource? _processCts;

    public bool IsRunning => _currentProcess is { HasExited: false };

    public ClaudeProcessService(ISettingsService settings, IDiagnosticLogger logger)
    {
        _settings = settings;
        _logger = logger;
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
            RedirectStandardInput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        var process = new Process { StartInfo = psi };
        _currentProcess = process;

        _logger.Log("PROCESS", $"Starting: {psi.FileName} {args}");

        bool started = false;
        string? startError = null;
        try
        {
            process.Start();
            started = true;
            _logger.Log("PROCESS", $"Started PID={process.Id}");
        }
        catch (Exception ex)
        {
            startError = ex.Message;
        }

        if (!started)
        {
            Interlocked.CompareExchange(ref _currentProcess, null, process);
            yield return new ClaudeStreamEvent
            {
                Type = "result",
                IsError = true,
                ResultText = $"Claude CLI 실행 실패: {startError}"
            };
            yield break;
        }

        // Keep stdin open for bidirectional communication (stream-json input format).
        // This allows us to respond to AskUserQuestion and permission requests.
        _stdinWriter = new StreamWriter(process.StandardInput.BaseStream, Encoding.UTF8)
        {
            AutoFlush = true
        };

        // Drain stderr asynchronously to prevent buffer deadlock
        var stderrBuilder = new StringBuilder();
        var stderrTask = Task.Run(async () =>
        {
            try
            {
                using var errReader = process.StandardError;
                while (await errReader.ReadLineAsync(ct) is { } errLine)
                {
                    stderrBuilder.AppendLine(errLine);
                    _logger.Log("STDERR", errLine);
                }
            }
            catch (OperationCanceledException) { }
            catch { /* ignore stderr read errors */ }
        }, ct);

        bool receivedResult = false;

        using var reader = process.StandardOutput;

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

            _logger.LogRawLine(line);

            ClaudeStreamEvent? evt;
            try
            {
                evt = JsonSerializer.Deserialize<ClaudeStreamEvent>(line);
            }
            catch (JsonException ex)
            {
                _logger.LogJsonError(line, ex);
                continue;
            }

            if (evt != null)
            {
                _logger.LogEvent(evt.Type, evt.Subtype);
                if (evt.Type == "result")
                    receivedResult = true;
                yield return evt;
            }
        }

        _logger.Log("STREAM", "EOF reached");

        // Clean up stdin
        CloseStdin();

        // Wait for stderr drain to complete
        try { await stderrTask; } catch { /* ignore */ }

        try
        {
            await process.WaitForExitAsync(ct);
        }
        catch (OperationCanceledException)
        {
            // Expected on cancel
        }

        if (process.HasExited)
            _logger.Log("PROCESS", $"Exited with code {process.ExitCode}");

        // If no result event was received and process exited with error, yield stderr as error
        if (!receivedResult && process.HasExited && process.ExitCode != 0)
        {
            var stderr = stderrBuilder.ToString().Trim();
            if (!string.IsNullOrEmpty(stderr))
            {
                yield return new ClaudeStreamEvent
                {
                    Type = "result",
                    IsError = true,
                    ResultText = $"CLI 오류 (exit code {process.ExitCode}): {stderr}"
                };
            }
        }

        Interlocked.CompareExchange(ref _currentProcess, null, process);
    }

    public async Task<string?> SendOneShotPromptAsync(
        string prompt,
        string? workingDirectory = null,
        string? model = null,
        CancellationToken cancellationToken = default)
    {
        var escapedPrompt = prompt.Replace("\\", "\\\\").Replace("\"", "\\\"");
        var args = $"-p \"{escapedPrompt}\" --output-format stream-json --max-turns 1";

        if (!string.IsNullOrEmpty(model))
            args += $" --model {model}";

        var psi = new ProcessStartInfo
        {
            FileName = _settings.Current.ClaudeCliPath,
            Arguments = args,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = workingDirectory ?? Environment.CurrentDirectory,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        using var process = new Process { StartInfo = psi };

        try
        {
            process.Start();
        }
        catch
        {
            return null;
        }

        var resultText = new StringBuilder();

        using var reader = process.StandardOutput;
        while (!cancellationToken.IsCancellationRequested)
        {
            string? line;
            try
            {
                line = await reader.ReadLineAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (line is null) break;
            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                var evt = JsonSerializer.Deserialize<ClaudeStreamEvent>(line);
                if (evt == null) continue;

                if (evt.Type == "assistant" && evt.Content != null)
                {
                    foreach (var c in evt.Content)
                    {
                        if (c.Type == "text" && c.Text != null)
                            resultText.Append(c.Text);
                    }
                }

                if (evt.Type == "result" && evt.ResultText != null && evt.IsError != true)
                {
                    if (resultText.Length == 0)
                        resultText.Append(evt.ResultText);
                }
            }
            catch (JsonException)
            {
                continue;
            }
        }

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                try { process.Kill(entireProcessTree: true); }
                catch { /* ignore */ }
            }
        }

        var result = resultText.ToString().Trim();
        return string.IsNullOrEmpty(result) ? null : result;
    }

    public async Task SendStdinMessageAsync(string jsonLine)
    {
        await _stdinLock.WaitAsync();
        try
        {
            if (_stdinWriter != null && _currentProcess is { HasExited: false })
            {
                await _stdinWriter.WriteLineAsync(jsonLine);
                await _stdinWriter.FlushAsync();
            }
        }
        finally
        {
            _stdinLock.Release();
        }
    }

    public void CancelCurrentProcess()
    {
        _processCts?.Cancel();
        CloseStdin();
        var process = Interlocked.Exchange(ref _currentProcess, null);
        if (process is { HasExited: false })
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Process may have already exited
            }
        }
    }

    public void Dispose()
    {
        CancelCurrentProcess();
        _processCts?.Dispose();
        _stdinLock.Dispose();
    }

    private void CloseStdin()
    {
        try
        {
            _stdinWriter?.Close();
            _stdinWriter = null;
        }
        catch { /* ignore */ }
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
        sb.Append(" --input-format stream-json");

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
        {
            foreach (var tool in s.AllowedTools)
                sb.Append($" --allowedTools {tool}");
        }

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
