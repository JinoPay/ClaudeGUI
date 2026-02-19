using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ClaudeGui.Models;

namespace ClaudeGui.ViewModels;

public partial class ChatMessageViewModel : ViewModelBase
{
    private readonly ChatMessage _message;

    [ObservableProperty]
    private string _content;

    [ObservableProperty]
    private bool _isStreaming;

    [ObservableProperty]
    private ObservableCollection<ToolUseInfo> _toolUsages = new();

    [ObservableProperty]
    private double? _cost;

    public MessageRole Role => _message.Role;
    public DateTime Timestamp => _message.Timestamp;
    public bool IsUser => Role == MessageRole.User;
    public bool IsAssistant => Role == MessageRole.Assistant;

    public ChatMessageViewModel(ChatMessage message)
    {
        _message = message;
        _content = message.Content;
        _isStreaming = message.IsStreaming;

        foreach (var tool in message.ToolUsages)
            _toolUsages.Add(tool);
    }

    public void AppendContent(string text)
    {
        Content += text;
        _message.Content = Content;
    }

    public void FinishStreaming()
    {
        IsStreaming = false;
        _message.IsStreaming = false;
    }

    public void AddToolUse(ToolUseInfo info)
    {
        ToolUsages.Add(info);
        _message.ToolUsages.Add(info);
    }

    public void UpdateLastToolResult(string? output)
    {
        if (ToolUsages.Count > 0)
        {
            var last = ToolUsages[ToolUsages.Count - 1];
            last.Output = output;
            // Force UI refresh by replacing the item
            ToolUsages[ToolUsages.Count - 1] = last;
        }
    }

    public void SetCost(double cost)
    {
        Cost = cost;
        _message.CostUsd = cost;
    }
}
