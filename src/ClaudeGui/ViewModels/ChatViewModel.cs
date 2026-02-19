using System;
using System.Collections.ObjectModel;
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
    private ChatSession _session;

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

    public string SessionName => _session.Name;

    public ChatViewModel(
        IClaudeProcessService claude,
        ISessionService sessionService)
    {
        _claude = claude;
        _sessionService = sessionService;
        _session = new ChatSession();
        WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    }

    public void LoadSession(ChatSession session)
    {
        _session = session;
        WorkingDirectory = session.WorkingDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        Messages.Clear();

        foreach (var msg in session.Messages)
            Messages.Add(new ChatMessageViewModel(msg));

        OnPropertyChanged(nameof(SessionName));
    }

    public void SetWorkingDirectory(string path)
    {
        WorkingDirectory = path;
        _session.WorkingDirectory = path;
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

        // Add placeholder assistant message for streaming
        var assistantMsg = new ChatMessage { Role = MessageRole.Assistant, IsStreaming = true };
        _session.Messages.Add(assistantMsg);
        var assistantVm = new ChatMessageViewModel(assistantMsg);
        Messages.Add(assistantVm);

        IsProcessing = true;

        try
        {
            bool isResume = _session.ClaudeSessionId != null;

            await foreach (var evt in _claude.SendPromptAsync(
                userPrompt,
                sessionId: _session.ClaudeSessionId,
                continueSession: isResume,
                workingDirectory: _session.WorkingDirectory ?? WorkingDirectory))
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
                if (evt.Content != null)
                {
                    foreach (var c in evt.Content)
                    {
                        if (c.Type == "text" && c.Text != null)
                            assistantVm.AppendContent(c.Text);
                    }
                }
                break;

            case "tool_use":
                var toolInfo = new ToolUseInfo
                {
                    ToolName = evt.Name ?? "Unknown",
                    Input = evt.Input?.ToString() ?? ""
                };
                assistantVm.AddToolUse(toolInfo);
                break;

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
}
