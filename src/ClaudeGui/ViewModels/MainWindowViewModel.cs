using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClaudeGui.Models;
using ClaudeGui.Services;

namespace ClaudeGui.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    private readonly ISessionService _sessionService;
    private readonly ISettingsService _settingsService;
    private readonly IClaudeProcessService _claudeProcess;

    [ObservableProperty]
    private ViewModelBase? _currentPage;

    [ObservableProperty]
    private SessionListViewModel _sessionList;

    [ObservableProperty]
    private bool _isSidebarVisible = true;

    [ObservableProperty]
    private string? _cliStatusMessage;

    public MainWindowViewModel(
        ISessionService sessionService,
        ISettingsService settingsService,
        IClaudeProcessService claudeProcess)
    {
        _sessionService = sessionService;
        _settingsService = settingsService;
        _claudeProcess = claudeProcess;

        _sessionList = new SessionListViewModel(sessionService);
        _sessionList.SessionSelected += OnSessionSelected;
    }

    public async Task InitializeAsync()
    {
        await _settingsService.LoadAsync();

        // Create initial chat after settings are loaded so RecentDirectories are available
        if (CurrentPage == null)
        {
            var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService);
            CurrentPage = chatVm;
        }

        await SessionList.LoadSessions();

        // Check CLI availability
        var (available, version, error) = await ClaudeCliHealthCheck.CheckAsync(
            _settingsService.Current.ClaudeCliPath);

        if (!available)
        {
            CliStatusMessage = $"Claude CLI를 찾을 수 없습니다: {error}\n설정에서 CLI 경로를 확인하세요.";
        }
    }

    [RelayCommand]
    private void NewChat()
    {
        var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService);
        CurrentPage = chatVm;
        SessionList.SelectedSession = null;
    }

    [RelayCommand]
    private void OpenSettings()
    {
        CurrentPage = new SettingsViewModel(_settingsService);
    }

    [RelayCommand]
    private void ToggleSidebar()
    {
        IsSidebarVisible = !IsSidebarVisible;
    }

    private void OnSessionSelected(ChatSession session)
    {
        var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService);
        chatVm.LoadSession(session);
        CurrentPage = chatVm;
    }
}
