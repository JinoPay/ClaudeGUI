using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClaudeGui.Services;

namespace ClaudeGui.ViewModels;

public partial class SettingsViewModel : ViewModelBase
{
    private readonly ISettingsService _settingsService;

    [ObservableProperty]
    private string _model;

    [ObservableProperty]
    private string _permissionMode;

    [ObservableProperty]
    private string _allowedToolsText;

    [ObservableProperty]
    private string? _appendSystemPrompt;

    [ObservableProperty]
    private string _themeVariant;

    [ObservableProperty]
    private string _claudeCliPath;

    [ObservableProperty]
    private int? _maxTurns;

    [ObservableProperty]
    private double? _maxBudgetUsd;

    [ObservableProperty]
    private string _language;

    [ObservableProperty]
    private string? _worktreeBasePath;

    [ObservableProperty]
    private string? _statusMessage;

    public List<string> ThemeOptions { get; } = new() { "Default", "Dark", "Light" };
    public List<string> PermissionModeOptions { get; } = new() { "default", "plan", "auto" };
    public List<string> ModelOptions { get; } = new() { "sonnet", "opus", "haiku" };
    public List<string> LanguageOptions { get; } = new() { "ko", "en" };

    public SettingsViewModel(ISettingsService settingsService)
    {
        _settingsService = settingsService;
        var s = settingsService.Current;
        _model = s.Model;
        _permissionMode = s.PermissionMode;
        _allowedToolsText = string.Join(", ", s.AllowedTools);
        _appendSystemPrompt = s.AppendSystemPrompt;
        _themeVariant = s.ThemeVariant;
        _claudeCliPath = s.ClaudeCliPath;
        _maxTurns = s.MaxTurns;
        _maxBudgetUsd = s.MaxBudgetUsd;
        _language = s.Language;
        _worktreeBasePath = s.WorktreeBasePath;
    }

    [RelayCommand]
    private async Task Save()
    {
        var s = _settingsService.Current;
        s.Model = Model;
        s.PermissionMode = PermissionMode;
        s.AllowedTools = AllowedToolsText
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .ToList();
        s.AppendSystemPrompt = AppendSystemPrompt;
        s.ThemeVariant = ThemeVariant;
        s.ClaudeCliPath = ClaudeCliPath;
        s.MaxTurns = MaxTurns;
        s.MaxBudgetUsd = MaxBudgetUsd;
        s.Language = Language;
        s.WorktreeBasePath = string.IsNullOrWhiteSpace(WorktreeBasePath) ? null : WorktreeBasePath.Trim();
        await _settingsService.SaveAsync();

        // Apply theme change immediately
        if (Application.Current != null)
        {
            Application.Current.RequestedThemeVariant = ThemeVariant switch
            {
                "Dark" => Avalonia.Styling.ThemeVariant.Dark,
                "Light" => Avalonia.Styling.ThemeVariant.Light,
                _ => Avalonia.Styling.ThemeVariant.Default
            };
        }

        StatusMessage = "설정이 저장되었습니다.";
    }
}
