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
    private readonly IWorkspaceService _workspaceService;

    [ObservableProperty]
    private ViewModelBase? _currentPage;

    [ObservableProperty]
    private WorkspaceListViewModel _workspaceList;

    [ObservableProperty]
    private bool _isSidebarVisible = true;

    [ObservableProperty]
    private string? _cliStatusMessage;

    public MainWindowViewModel(
        ISessionService sessionService,
        ISettingsService settingsService,
        IClaudeProcessService claudeProcess,
        IWorkspaceService workspaceService,
        IGitService gitService)
    {
        _sessionService = sessionService;
        _settingsService = settingsService;
        _claudeProcess = claudeProcess;
        _workspaceService = workspaceService;

        _workspaceList = new WorkspaceListViewModel(workspaceService, sessionService, gitService);
        _workspaceList.SessionSelected += OnSessionSelected;
        _workspaceList.NewChatInWorkspaceRequested += OnNewChatInWorkspace;
    }

    public async Task InitializeAsync()
    {
        await _settingsService.LoadAsync();

        // Create initial chat after settings are loaded so RecentDirectories are available
        if (CurrentPage == null)
        {
            var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService, _workspaceService);
            CurrentPage = chatVm;
        }

        await WorkspaceList.LoadAsync();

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
        var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService, _workspaceService);
        CurrentPage = chatVm;
        WorkspaceList.SelectedSession = null;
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
        var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService, _workspaceService);
        chatVm.LoadSession(session);
        CurrentPage = chatVm;
    }

    private void OnNewChatInWorkspace(Workspace workspace)
    {
        var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService, _workspaceService);
        chatVm.AssignWorkspace(workspace);
        CurrentPage = chatVm;
    }
}
