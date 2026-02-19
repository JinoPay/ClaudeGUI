using System;
using System.Linq;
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
    private readonly IDiagnosticLogger _diagnosticLogger;

    [ObservableProperty]
    private ViewModelBase? _currentPage;

    [ObservableProperty]
    private WorkspaceListViewModel _workspaceList;

    [ObservableProperty]
    private bool _isSidebarVisible = true;

    [ObservableProperty]
    private string? _cliStatusMessage;

    [ObservableProperty]
    private bool _isDebugPanelVisible;

    [ObservableProperty]
    private DebugLogViewModel? _debugLogViewModel;

    public MainWindowViewModel(
        ISessionService sessionService,
        ISettingsService settingsService,
        IClaudeProcessService claudeProcess,
        IWorkspaceService workspaceService,
        IGitService gitService,
        IDiagnosticLogger diagnosticLogger)
    {
        _sessionService = sessionService;
        _settingsService = settingsService;
        _claudeProcess = claudeProcess;
        _workspaceService = workspaceService;
        _diagnosticLogger = diagnosticLogger;

        _workspaceList = new WorkspaceListViewModel(workspaceService, sessionService, gitService);
        _workspaceList.SessionSelected += OnSessionSelected;
        _workspaceList.NewChatInWorkspaceRequested += OnNewChatInWorkspace;
        _workspaceList.SessionArchived += OnSessionArchived;
    }

    public async Task InitializeAsync()
    {
        await _settingsService.LoadAsync();
        await MigrateUnassignedSessionsAsync();
        await WorkspaceList.LoadAsync();

        var lastId = _settingsService.Current.LastActiveWorkspaceId;
        if (lastId != null)
        {
            var ws = await _workspaceService.GetWorkspaceAsync(lastId);
            if (ws != null)
            {
                OnNewChatInWorkspace(ws);
                await CheckCliAsync();
                return;
            }
        }

        if (WorkspaceList.Workspaces.Count > 0)
            OnNewChatInWorkspace(WorkspaceList.Workspaces[0].Workspace);
        else
            CurrentPage = new WelcomeViewModel();

        await CheckCliAsync();
    }

    private async Task CheckCliAsync()
    {
        var (available, version, error) = await ClaudeCliHealthCheck.CheckAsync(
            _settingsService.Current.ClaudeCliPath);

        if (!available)
        {
            CliStatusMessage = $"Claude CLI를 찾을 수 없습니다: {error}\n설정에서 CLI 경로를 확인하세요.";
        }
    }

    private Workspace? _defaultWorkspaceCache;

    private async Task MigrateUnassignedSessionsAsync()
    {
        var allSessions = await _sessionService.GetAllSessionsAsync();
        var unassigned = allSessions.Where(s => string.IsNullOrEmpty(s.WorkspaceId)).ToList();

        if (unassigned.Count == 0) return;

        _defaultWorkspaceCache = null;

        foreach (var session in unassigned)
        {
            if (!string.IsNullOrEmpty(session.WorkingDirectory))
            {
                try
                {
                    var workspace = await _workspaceService.CreateWorkspaceAsync(session.WorkingDirectory);
                    session.WorkspaceId = workspace.Id;
                }
                catch
                {
                    session.WorkspaceId = (await GetOrCreateDefaultWorkspaceAsync()).Id;
                }
            }
            else
            {
                session.WorkspaceId = (await GetOrCreateDefaultWorkspaceAsync()).Id;
            }

            await _sessionService.SaveSessionAsync(session);
        }
    }

    private async Task<Workspace> GetOrCreateDefaultWorkspaceAsync()
    {
        if (_defaultWorkspaceCache != null) return _defaultWorkspaceCache;
        var homePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        _defaultWorkspaceCache = await _workspaceService.CreateWorkspaceAsync(homePath, "기본 워크스페이스");
        return _defaultWorkspaceCache;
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

    [RelayCommand]
    private void ToggleDebugPanel()
    {
        IsDebugPanelVisible = !IsDebugPanelVisible;
        if (IsDebugPanelVisible && DebugLogViewModel == null)
            DebugLogViewModel = new DebugLogViewModel(_diagnosticLogger);
    }

    private void OnSessionArchived(ChatSession archived)
    {
        if (CurrentPage is ChatViewModel chatVm && chatVm.SessionId == archived.Id)
            CurrentPage = new WelcomeViewModel();
    }

    private async void OnSessionSelected(ChatSession session)
    {
        var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService, _workspaceService, _diagnosticLogger);
        chatVm.LoadSession(session);
        CurrentPage = chatVm;

        _settingsService.Current.LastActiveWorkspaceId = session.WorkspaceId;
        await _settingsService.SaveAsync();
    }

    private async void OnNewChatInWorkspace(Workspace workspace)
    {
        var chatVm = new ChatViewModel(_claudeProcess, _sessionService, _settingsService, _workspaceService, _diagnosticLogger);
        chatVm.AssignWorkspace(workspace);
        CurrentPage = chatVm;

        _settingsService.Current.LastActiveWorkspaceId = workspace.Id;
        await _settingsService.SaveAsync();
    }
}
