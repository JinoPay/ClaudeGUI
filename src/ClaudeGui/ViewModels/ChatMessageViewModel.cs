using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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

    // === AskUserQuestion support ===
    [ObservableProperty]
    private bool _hasUserQuestion;

    [ObservableProperty]
    private ObservableCollection<UserQuestionViewModel> _userQuestions = new();

    [ObservableProperty]
    private bool _isQuestionAnswered;

    // === Task (SubAgent) support ===
    [ObservableProperty]
    private ObservableCollection<TaskInfoViewModel> _tasks = new();

    // === Markdown rendering ===
    /// <summary>
    /// True when the assistant message is finalized and should be rendered as markdown.
    /// During streaming, content is shown as plain text for performance.
    /// </summary>
    [ObservableProperty]
    private bool _isMarkdownReady;

    public MessageRole Role => _message.Role;
    public DateTime Timestamp => _message.Timestamp;
    public bool IsUser => Role == MessageRole.User;
    public bool IsAssistant => Role == MessageRole.Assistant;

    /// <summary>
    /// Fired when the user answers an AskUserQuestion.
    /// EventArgs: (toolUseId, answersJson)
    /// </summary>
    public event Action<string, string>? QuestionAnsweredEvent;

    private string? _pendingToolUseId;

    public ChatMessageViewModel(ChatMessage message)
    {
        _message = message;
        _content = message.Content;
        _isStreaming = message.IsStreaming;

        // For completed assistant messages (loaded from history), enable markdown immediately
        if (message.Role == MessageRole.Assistant && !message.IsStreaming && !string.IsNullOrEmpty(message.Content))
            _isMarkdownReady = true;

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
        // Enable markdown rendering for assistant messages after streaming completes
        if (IsAssistant && !string.IsNullOrEmpty(Content))
            IsMarkdownReady = true;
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

    /// <summary>
    /// Show AskUserQuestion UI with the given questions.
    /// </summary>
    public void ShowUserQuestion(string toolUseId, AskUserQuestionData data)
    {
        _pendingToolUseId = toolUseId;
        UserQuestions.Clear();

        foreach (var q in data.Questions)
        {
            var qvm = new UserQuestionViewModel(q);
            qvm.OptionSelected += OnQuestionOptionSelected;
            UserQuestions.Add(qvm);
        }

        HasUserQuestion = true;
        IsQuestionAnswered = false;
    }

    private void OnQuestionOptionSelected()
    {
        // Check if all questions have been answered
        if (UserQuestions.All(q => q.HasAnswer))
        {
            SubmitAnswers();
        }
    }

    private void SubmitAnswers()
    {
        if (_pendingToolUseId == null || IsQuestionAnswered) return;

        // Build answers dictionary: question text -> selected label(s)
        var answers = new Dictionary<string, string>();
        foreach (var q in UserQuestions)
        {
            if (q.MultiSelect)
            {
                var selected = q.Options
                    .Where(o => o.IsSelected)
                    .Select(o => o.Label);
                answers[q.QuestionText] = string.Join(", ", selected);
            }
            else
            {
                var selected = q.Options.FirstOrDefault(o => o.IsSelected);
                if (selected != null)
                    answers[q.QuestionText] = selected.Label;
                else if (!string.IsNullOrEmpty(q.CustomAnswer))
                    answers[q.QuestionText] = q.CustomAnswer;
            }
        }

        IsQuestionAnswered = true;
        HasUserQuestion = false;

        // Build display text showing the user's choices
        var choiceDisplay = string.Join("\n", answers.Select(kv => $"  {kv.Key}: {kv.Value}"));
        AppendContent($"\n\n📋 답변 완료:\n{choiceDisplay}");

        // Fire event with toolUseId and serialized answers
        var answersJson = System.Text.Json.JsonSerializer.Serialize(answers);
        QuestionAnsweredEvent?.Invoke(_pendingToolUseId, answersJson);
    }
}

/// <summary>
/// ViewModel for a single question in AskUserQuestion.
/// </summary>
public partial class UserQuestionViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _questionText;

    [ObservableProperty]
    private string _header;

    [ObservableProperty]
    private bool _multiSelect;

    [ObservableProperty]
    private ObservableCollection<UserQuestionOptionViewModel> _options = new();

    [ObservableProperty]
    private bool _hasAnswer;

    [ObservableProperty]
    private string _customAnswer = string.Empty;

    [ObservableProperty]
    private bool _showCustomInput;

    public event Action? OptionSelected;

    public UserQuestionViewModel(UserQuestion question)
    {
        _questionText = question.Question;
        _header = question.Header;
        _multiSelect = question.MultiSelect;

        foreach (var opt in question.Options)
        {
            var optVm = new UserQuestionOptionViewModel(opt.Label, opt.Description);
            optVm.Selected += () => OnOptionClicked(optVm);
            Options.Add(optVm);
        }

        // Always add "Other" option
        var otherVm = new UserQuestionOptionViewModel("Other", "직접 입력");
        otherVm.Selected += () => OnOtherClicked();
        Options.Add(otherVm);
    }

    private void OnOptionClicked(UserQuestionOptionViewModel clickedOpt)
    {
        if (MultiSelect)
        {
            clickedOpt.IsSelected = !clickedOpt.IsSelected;
            // "Other" option - uncheck if another is selected
            var otherOpt = Options.LastOrDefault();
            if (otherOpt != null && otherOpt.Label == "Other" && clickedOpt != otherOpt)
            {
                ShowCustomInput = false;
                if (otherOpt.IsSelected) otherOpt.IsSelected = false;
            }
            HasAnswer = Options.Any(o => o.IsSelected);
        }
        else
        {
            // Single select: uncheck all others
            foreach (var o in Options)
                o.IsSelected = false;
            clickedOpt.IsSelected = true;
            ShowCustomInput = false;
            HasAnswer = true;
        }

        OptionSelected?.Invoke();
    }

    private void OnOtherClicked()
    {
        if (!MultiSelect)
        {
            foreach (var o in Options)
                o.IsSelected = false;
        }
        ShowCustomInput = true;
    }

    [RelayCommand]
    private void SubmitCustomAnswer()
    {
        if (string.IsNullOrWhiteSpace(CustomAnswer)) return;

        // Deselect all predefined options
        foreach (var o in Options)
            o.IsSelected = false;

        HasAnswer = true;
        ShowCustomInput = false;
        OptionSelected?.Invoke();
    }
}

/// <summary>
/// ViewModel for a single option in a question.
/// </summary>
public partial class UserQuestionOptionViewModel : ViewModelBase
{
    [ObservableProperty]
    private string _label;

    [ObservableProperty]
    private string _description;

    [ObservableProperty]
    private bool _isSelected;

    public event Action? Selected;

    public UserQuestionOptionViewModel(string label, string description)
    {
        _label = label;
        _description = description;
    }

    [RelayCommand]
    private void Select()
    {
        Selected?.Invoke();
    }
}
