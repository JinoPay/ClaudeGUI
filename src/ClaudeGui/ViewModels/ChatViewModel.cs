using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
    private ObservableCollection<string> _recentDirectories = new();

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
        WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        SelectedModel = settingsService.Current.Model;
        SelectedPermissionMode = settingsService.Current.PermissionMode;

        foreach (var dir in settingsService.Current.RecentDirectories)
            RecentDirectories.Add(dir);
    }

    public void LoadSession(ChatSession session)
    {
        _session = session;
        WorkingDirectory = session.WorkingDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        WorkspaceId = session.WorkspaceId;
        Messages.Clear();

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

    public async void SetWorkingDirectory(string path)
    {
        WorkingDirectory = path;
        _session.WorkingDirectory = path;
        await _settingsService.AddRecentDirectoryAsync(path);

        RecentDirectories.Clear();
        foreach (var dir in _settingsService.Current.RecentDirectories)
            RecentDirectories.Add(dir);

        // 자동 워크스페이스 연결
        try
        {
            var workspace = await _workspaceService.CreateWorkspaceAsync(path);
            WorkspaceId = workspace.Id;
            WorkspaceName = workspace.Name;
            _session.WorkspaceId = workspace.Id;
        }
        catch { }  // 실패 시 미분류로 유지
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
        Messages.Add(assistantVm);

        IsProcessing = true;
        _toolInputAccumulator = string.Empty;

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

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
            assistantVm.FinishStreaming();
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
                            assistantVm.AppendContent(c.Text);
                    }
                }
                break;
            }

            case "stream_event":
                ProcessInnerStreamEvent(evt.Event, assistantVm);
                break;

            case "tool_use":
            {
                var toolInfo = new ToolUseInfo
                {
                    ToolName = evt.Name ?? "Unknown",
                    Input = evt.Input?.ToString() ?? ""
                };
                assistantVm.AddToolUse(toolInfo);
                break;
            }

            case "tool_result":
                assistantVm.UpdateLastToolResult(evt.Output);
                break;

            case "result":
                if (evt.TotalCostUsd.HasValue)
                    assistantVm.SetCost(evt.TotalCostUsd.Value);
                if (evt.IsError == true && evt.ResultText != null)
                    ErrorMessage = evt.ResultText;
                break;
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
                    var toolInfo = new ToolUseInfo
                    {
                        ToolName = detail.ContentBlock.Name ?? "Unknown",
                        Input = ""
                    };
                    assistantVm.AddToolUse(toolInfo);
                }
                break;

            case "content_block_stop":
                if (_toolInputAccumulator.Length > 0 && assistantVm.ToolUsages.Count > 0)
                {
                    var lastTool = assistantVm.ToolUsages[assistantVm.ToolUsages.Count - 1];
                    lastTool.Input = _toolInputAccumulator;
                    assistantVm.ToolUsages[assistantVm.ToolUsages.Count - 1] = lastTool;
                    _toolInputAccumulator = string.Empty;
                }
                break;

            case "message_start":
            case "message_delta":
            case "message_stop":
                // These are message-level events; no action needed for content display
                break;
        }
    }
}
