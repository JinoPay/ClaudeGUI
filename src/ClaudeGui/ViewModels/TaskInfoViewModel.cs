using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using ClaudeGui.Models;

namespace ClaudeGui.ViewModels;

public partial class TaskInfoViewModel : ViewModelBase
{
    private readonly TaskInfo _taskInfo;

    [ObservableProperty]
    private string _subagentType;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private string _prompt;

    [ObservableProperty]
    private TaskStatus _status;

    [ObservableProperty]
    private string _content = string.Empty;

    [ObservableProperty]
    private ObservableCollection<ToolUseInfo> _innerToolUsages = new();

    [ObservableProperty]
    private string? _result;

    [ObservableProperty]
    private bool _isExpanded;

    public string ToolUseId => _taskInfo.ToolUseId;

    public string StatusIcon => Status switch
    {
        TaskStatus.Running => "⏳",
        TaskStatus.Completed => "✅",
        TaskStatus.Error => "❌",
        _ => "❓"
    };

    public bool IsRunning => Status == TaskStatus.Running;

    public TaskInfoViewModel(TaskInfo taskInfo)
    {
        _taskInfo = taskInfo;
        _subagentType = taskInfo.SubagentType;
        _description = taskInfo.Description;
        _prompt = taskInfo.Prompt;
        _status = taskInfo.Status;
        _content = taskInfo.Content;
        _result = taskInfo.Result;
    }

    public void AppendContent(string text)
    {
        Content += text;
        _taskInfo.Content = Content;
    }

    public void AddInnerToolUse(ToolUseInfo info)
    {
        InnerToolUsages.Add(info);
        _taskInfo.InnerToolUsages.Add(info);
    }

    public void UpdateLastInnerToolResult(string? output)
    {
        if (InnerToolUsages.Count > 0)
        {
            var last = InnerToolUsages[InnerToolUsages.Count - 1];
            last.Output = output;
            InnerToolUsages[InnerToolUsages.Count - 1] = last;
        }
    }

    public void Complete(string? result = null)
    {
        Status = TaskStatus.Completed;
        _taskInfo.Status = TaskStatus.Completed;
        Result = result;
        _taskInfo.Result = result;
        OnPropertyChanged(nameof(StatusIcon));
        OnPropertyChanged(nameof(IsRunning));
    }

    public void SetError(string? error = null)
    {
        Status = TaskStatus.Error;
        _taskInfo.Status = TaskStatus.Error;
        Result = error;
        _taskInfo.Result = error;
        OnPropertyChanged(nameof(StatusIcon));
        OnPropertyChanged(nameof(IsRunning));
    }
}
