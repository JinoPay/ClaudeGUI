using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClaudeGui.Models;
using ClaudeGui.Services;

namespace ClaudeGui.ViewModels;

public partial class ChatViewModel : ViewModelBase
{
    private readonly IClaudeProcessService _claude;
    private readonly ISessionService _sessionService;
    private readonly ISettingsService _settingsService;
    private readonly IWorkspaceService _workspaceService;
    private ChatSession _session;
    private string _toolInputAccumulator = string.Empty;
    private string? _currentToolUseId;
    private string? _currentToolName;

    // Task (SubAgent) tracking: a stack to handle nested tasks
    private readonly Stack<TaskInfoViewModel> _taskStack = new();

    [ObservableProperty]
    private ObservableCollection<ChatMessageViewModel> _messages = new();

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private bool _isProcessing;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string _workingDirectory = string.Empty;

    [ObservableProperty]
    private string _selectedModel = string.Empty;

    [ObservableProperty]
    private string _selectedPermissionMode = "default";

    [ObservableProperty]
    private string? _workspaceId;

    [ObservableProperty]
    private string? _workspaceName;

    public string SessionName => _session.Name;

    public List<string> ModelOptions { get; } = new() { "sonnet", "opus", "haiku" };
    public List<string> PermissionModeOptions { get; } = new() { "default", "plan", "auto" };

    public ChatViewModel(
        IClaudeProcessService claude,
        ISessionService sessionService,
        ISettingsService settingsService,
        IWorkspaceService workspaceService)
    {
        _claude = claude;
        _sessionService = sessionService;
        _settingsService = settingsService;
        _workspaceService = workspaceService;
        _session = new ChatSession();
        SelectedModel = settingsService.Current.Model;
        SelectedPermissionMode = settingsService.Current.PermissionMode;
    }

    public async void LoadSession(ChatSession session)
    {
        _session = session;
        WorkspaceId = session.WorkspaceId;
        Messages.Clear();

        var workspace = await _workspaceService.GetWorkspaceAsync(session.WorkspaceId);
        if (workspace != null)
        {
            WorkspaceName = workspace.Name;
            WorkingDirectory = workspace.WorktreePath ?? workspace.RootPath;
        }
        else
        {
            WorkingDirectory = session.WorkingDirectory ?? string.Empty;
        }

        if (session.ModelOverride != null)
            SelectedModel = session.ModelOverride;
        if (session.PermissionModeOverride != null)
            SelectedPermissionMode = session.PermissionModeOverride;

        foreach (var msg in session.Messages)
            Messages.Add(new ChatMessageViewModel(msg));

        OnPropertyChanged(nameof(SessionName));
    }

    public void AssignWorkspace(Workspace workspace)
    {
        WorkspaceId = workspace.Id;
        WorkspaceName = workspace.Name;
        _session.WorkspaceId = workspace.Id;
        WorkingDirectory = workspace.WorktreePath ?? workspace.RootPath;
        _session.WorkingDirectory = WorkingDirectory;
    }

    [RelayCommand]
    private async Task SendMessage()
    {
        if (string.IsNullOrWhiteSpace(InputText) || IsProcessing)
            return;

        var userPrompt = InputText.Trim();
        InputText = string.Empty;
        ErrorMessage = null;

        // Add user message
        var userMsg = new ChatMessage { Role = MessageRole.User, Content = userPrompt };
        _session.Messages.Add(userMsg);
        Messages.Add(new ChatMessageViewModel(userMsg));

        // Auto-name session from first prompt
        if (_session.Messages.Count == 1)
        {
            _session.Name = userPrompt.Length > 50 ? userPrompt[..50] + "..." : userPrompt;
            OnPropertyChanged(nameof(SessionName));
        }

        // Store per-session overrides
        _session.ModelOverride = SelectedModel != _settingsService.Current.Model ? SelectedModel : null;
        _session.PermissionModeOverride = SelectedPermissionMode != _settingsService.Current.PermissionMode ? SelectedPermissionMode : null;

        // Add placeholder assistant message for streaming
        var assistantMsg = new ChatMessage { Role = MessageRole.Assistant, IsStreaming = true };
        _session.Messages.Add(assistantMsg);
        var assistantVm = new ChatMessageViewModel(assistantMsg);
        // Subscribe to answer events
        assistantVm.QuestionAnsweredEvent += OnQuestionAnsweredEvent;
        Messages.Add(assistantVm);

        IsProcessing = true;
        _toolInputAccumulator = string.Empty;
        _currentToolUseId = null;
        _currentToolName = null;
        _taskStack.Clear();

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(15));

        try
        {
            bool isResume = _session.ClaudeSessionId != null;

            var options = new ClaudeProcessOptions
            {
                ModelOverride = SelectedModel,
                PermissionModeOverride = SelectedPermissionMode
            };

            await foreach (var evt in _claude.SendPromptAsync(
                userPrompt,
                sessionId: _session.ClaudeSessionId,
                continueSession: isResume,
                workingDirectory: _session.WorkingDirectory ?? WorkingDirectory,
                options: options,
                cancellationToken: timeoutCts.Token))
            {
                ProcessStreamEvent(evt, assistantVm);
            }
        }
        catch (OperationCanceledException)
        {
            assistantVm.AppendContent("\n\n[취소됨]");
        }
        catch (Exception ex)
        {
            ErrorMessage = $"오류: {ex.Message}";
        }
        finally
        {
            assistantVm.QuestionAnsweredEvent -= OnQuestionAnsweredEvent;
            assistantVm.FinishStreaming();
            // Complete any remaining tasks
            while (_taskStack.Count > 0)
            {
                _taskStack.Pop().Complete("[세션 종료]");
            }
            IsProcessing = false;
            _session.UpdatedAt = DateTime.UtcNow;
            await _sessionService.SaveSessionAsync(_session);
        }
    }

    [RelayCommand]
    private void CancelGeneration()
    {
        _claude.CancelCurrentProcess();
    }

    /// <summary>
    /// Called when user answers an AskUserQuestion. Sends the response back to CLI via stdin.
    /// </summary>
    private async void OnQuestionAnsweredEvent(string toolUseId, string answersJson)
    {
        try
        {
            // Parse answers from JSON
            var answers = JsonSerializer.Deserialize<Dictionary<string, string>>(answersJson)
                          ?? new Dictionary<string, string>();

            // Build the response JSON for the CLI's stdin (stream-json format)
            var responseObj = new
            {
                type = "tool_result",
                tool_use_id = toolUseId,
                content = JsonSerializer.Serialize(new { answers })
            };

            var json = JsonSerializer.Serialize(responseObj);
            await _claude.SendStdinMessageAsync(json);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"응답 전송 오류: {ex.Message}";
        }
    }

    private void ProcessStreamEvent(ClaudeStreamEvent evt, ChatMessageViewModel assistantVm)
    {
        switch (evt.Type)
        {
            case "system" when evt.Subtype == "init":
                _session.ClaudeSessionId = evt.SessionId;
                break;

            case "assistant":
            {
                var contentList = evt.Content ?? evt.Message?.Content;
                if (contentList != null)
                {
                    foreach (var c in contentList)
                    {
                        if (c.Type == "text" && c.Text != null)
                        {
                            if (_taskStack.Count > 0)
                                _taskStack.Peek().AppendContent(c.Text);
                            else
                                assistantVm.AppendContent(c.Text);
                        }
                    }
                }
                break;
            }

            case "stream_event":
                ProcessInnerStreamEvent(evt.Event, assistantVm);
                break;

            case "tool_use":
            {
                // Check if this is an AskUserQuestion tool
                if (evt.Name == "AskUserQuestion" && evt.Input.HasValue)
                {
                    HandleAskUserQuestion(evt, assistantVm);
                    break;
                }

                // Check if this is a Task (SubAgent) tool
                if (evt.Name == "Task" && evt.Input.HasValue)
                {
                    HandleTaskStart(evt, assistantVm);
                    break;
                }

                // Regular tool
                var toolInfo = new ToolUseInfo
                {
                    ToolName = evt.Name ?? "Unknown",
                    ToolUseId = evt.ToolUseId,
                    Input = evt.Input?.ToString() ?? ""
                };

                if (_taskStack.Count > 0)
                    _taskStack.Peek().AddInnerToolUse(toolInfo);
                else
                    assistantVm.AddToolUse(toolInfo);
                break;
            }

            case "tool_result":
            {
                // Check if this result is for a Task
                if (_taskStack.Count > 0 && evt.ToolUseId == _taskStack.Peek().ToolUseId)
                {
                    var task = _taskStack.Pop();
                    if (evt.IsError == true)
                        task.SetError(evt.Output);
                    else
                        task.Complete(evt.Output);
                }
                else if (_taskStack.Count > 0)
                {
                    // Inner tool result within a task
                    _taskStack.Peek().UpdateLastInnerToolResult(evt.Output);
                }
                else
                {
                    assistantVm.UpdateLastToolResult(evt.Output);
                }
                break;
            }

            case "result":
                if (evt.TotalCostUsd.HasValue)
                    assistantVm.SetCost(evt.TotalCostUsd.Value);
                if (evt.IsError == true && evt.ResultText != null)
                    ErrorMessage = evt.ResultText;
                break;
        }
    }

    /// <summary>
    /// Handle a Task (SubAgent) tool_use event.
    /// </summary>
    private void HandleTaskStart(ClaudeStreamEvent evt, ChatMessageViewModel assistantVm)
    {
        try
        {
            var inputJson = evt.Input?.GetRawText() ?? "{}";
            var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
            using var doc = JsonDocument.Parse(inputJson);
            var root = doc.RootElement;

            var subagentType = root.TryGetProperty("subagent_type", out var st) ? st.GetString() ?? "" : "";
            var description = root.TryGetProperty("description", out var desc) ? desc.GetString() ?? "" : "";
            var prompt = root.TryGetProperty("prompt", out var p) ? p.GetString() ?? "" : "";

            var taskInfo = new TaskInfo
            {
                ToolUseId = evt.ToolUseId ?? string.Empty,
                SubagentType = subagentType,
                Description = description,
                Prompt = prompt,
                Status = Models.TaskStatus.Running
            };

            var taskVm = new TaskInfoViewModel(taskInfo);
            _taskStack.Push(taskVm);
            assistantVm.Tasks.Add(taskVm);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Task 파싱 오류: {ex.Message}";
        }
    }

    /// <summary>
    /// Handle AskUserQuestion tool_use event by parsing questions and showing UI.
    /// </summary>
    private void HandleAskUserQuestion(ClaudeStreamEvent evt, ChatMessageViewModel assistantVm)
    {
        try
        {
            var toolUseId = evt.ToolUseId ?? string.Empty;
            var inputJson = evt.Input?.GetRawText() ?? "{}";
            var data = JsonSerializer.Deserialize<AskUserQuestionData>(inputJson, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (data?.Questions != null && data.Questions.Count > 0)
            {
                // Re-subscribe event handler since ShowUserQuestion sets up new question VMs
                assistantVm.QuestionAnsweredEvent -= OnQuestionAnsweredEvent;
                assistantVm.QuestionAnsweredEvent += OnQuestionAnsweredEvent;

                assistantVm.ShowUserQuestion(toolUseId, data);

                // Show a tool usage entry for display
                var toolInfo = new ToolUseInfo
                {
                    ToolName = "AskUserQuestion",
                    ToolUseId = toolUseId,
                    Input = $"질문 {data.Questions.Count}개"
                };
                assistantVm.AddToolUse(toolInfo);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"AskUserQuestion 파싱 오류: {ex.Message}";
        }
    }

    private void ProcessInnerStreamEvent(StreamEventDetail? detail, ChatMessageViewModel assistantVm)
    {
        if (detail == null) return;

        switch (detail.Type)
        {
            case "content_block_delta":
                if (detail.Delta?.Type == "text_delta" && detail.Delta.Text != null)
                {
                    if (_taskStack.Count > 0)
                        _taskStack.Peek().AppendContent(detail.Delta.Text);
                    else
                        assistantVm.AppendContent(detail.Delta.Text);
                }
                else if (detail.Delta?.Type == "input_json_delta" && detail.Delta.PartialJson != null)
                {
                    _toolInputAccumulator += detail.Delta.PartialJson;
                }
                break;

            case "content_block_start":
                if (detail.ContentBlock?.Type == "tool_use")
                {
                    _toolInputAccumulator = string.Empty;
                    _currentToolUseId = detail.ContentBlock.Id;
                    _currentToolName = detail.ContentBlock.Name;

                    // Don't add tool_use entry yet for Task — we'll handle it in content_block_stop
                    if (_currentToolName != "Task" && _currentToolName != "AskUserQuestion")
                    {
                        var toolInfo = new ToolUseInfo
                        {
                            ToolName = detail.ContentBlock.Name ?? "Unknown",
                            ToolUseId = detail.ContentBlock.Id,
                            Input = ""
                        };

                        if (_taskStack.Count > 0)
                            _taskStack.Peek().AddInnerToolUse(toolInfo);
                        else
                            assistantVm.AddToolUse(toolInfo);
                    }
                }
                break;

            case "content_block_stop":
                if (_toolInputAccumulator.Length > 0)
                {
                    // Handle Task tool accumulated via streaming
                    if (_currentToolName == "Task")
                    {
                        TryHandleStreamedTask(_currentToolUseId, _toolInputAccumulator, assistantVm);
                    }
                    else if (_currentToolName == "AskUserQuestion")
                    {
                        var toolInfo = new ToolUseInfo
                        {
                            ToolName = "AskUserQuestion",
                            ToolUseId = _currentToolUseId,
                            Input = _toolInputAccumulator
                        };
                        TryHandleStreamedAskUserQuestion(toolInfo, assistantVm);
                    }
                    else
                    {
                        // Update the last tool's input
                        if (_taskStack.Count > 0)
                        {
                            var task = _taskStack.Peek();
                            if (task.InnerToolUsages.Count > 0)
                            {
                                var last = task.InnerToolUsages[task.InnerToolUsages.Count - 1];
                                last.Input = _toolInputAccumulator;
                                task.InnerToolUsages[task.InnerToolUsages.Count - 1] = last;
                            }
                        }
                        else if (assistantVm.ToolUsages.Count > 0)
                        {
                            var lastTool = assistantVm.ToolUsages[assistantVm.ToolUsages.Count - 1];
                            lastTool.Input = _toolInputAccumulator;
                            assistantVm.ToolUsages[assistantVm.ToolUsages.Count - 1] = lastTool;
                        }
                    }

                    _toolInputAccumulator = string.Empty;
                }
                _currentToolUseId = null;
                _currentToolName = null;
                break;

            case "message_start":
            case "message_delta":
            case "message_stop":
                break;
        }
    }

    /// <summary>
    /// Handle Task tool that arrived via streaming content_block events.
    /// </summary>
    private void TryHandleStreamedTask(string? toolUseId, string inputJson, ChatMessageViewModel assistantVm)
    {
        try
        {
            using var doc = JsonDocument.Parse(inputJson);
            var root = doc.RootElement;

            var subagentType = root.TryGetProperty("subagent_type", out var st) ? st.GetString() ?? "" : "";
            var description = root.TryGetProperty("description", out var desc) ? desc.GetString() ?? "" : "";
            var prompt = root.TryGetProperty("prompt", out var p) ? p.GetString() ?? "" : "";

            var taskInfo = new TaskInfo
            {
                ToolUseId = toolUseId ?? string.Empty,
                SubagentType = subagentType,
                Description = description,
                Prompt = prompt,
                Status = Models.TaskStatus.Running
            };

            var taskVm = new TaskInfoViewModel(taskInfo);
            _taskStack.Push(taskVm);
            assistantVm.Tasks.Add(taskVm);
        }
        catch
        {
            // Not a valid Task JSON, ignore
        }
    }

    /// <summary>
    /// Handle AskUserQuestion that arrived via streaming content_block events.
    /// </summary>
    private void TryHandleStreamedAskUserQuestion(ToolUseInfo toolInfo, ChatMessageViewModel assistantVm)
    {
        try
        {
            var data = JsonSerializer.Deserialize<AskUserQuestionData>(toolInfo.Input, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (data?.Questions != null && data.Questions.Count > 0)
            {
                var toolUseId = toolInfo.ToolUseId ?? string.Empty;

                assistantVm.QuestionAnsweredEvent -= OnQuestionAnsweredEvent;
                assistantVm.QuestionAnsweredEvent += OnQuestionAnsweredEvent;

                assistantVm.ShowUserQuestion(toolUseId, data);

                // Also add as regular tool display entry
                assistantVm.AddToolUse(new ToolUseInfo
                {
                    ToolName = "AskUserQuestion",
                    ToolUseId = toolUseId,
                    Input = $"질문 {data.Questions.Count}개"
                });
            }
        }
        catch
        {
            // Not valid AskUserQuestion JSON, ignore
        }
    }
}
