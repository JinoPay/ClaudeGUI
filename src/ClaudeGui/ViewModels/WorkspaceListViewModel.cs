using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ClaudeGui.Models;
using ClaudeGui.Services;

namespace ClaudeGui.ViewModels;

public partial class WorkspaceListViewModel : ViewModelBase
{
    private readonly IWorkspaceService _workspaceService;
    private readonly ISessionService _sessionService;
    private readonly IGitService _gitService;

    [ObservableProperty]
    private ObservableCollection<WorkspaceItemViewModel> _workspaces = new();

    [ObservableProperty]
    private ObservableCollection<SessionItemViewModel> _unassignedSessions = new();

    [ObservableProperty]
    private SessionItemViewModel? _selectedSession;

    [ObservableProperty]
    private bool _isUnassignedExpanded = true;

    [ObservableProperty]
    private bool _showArchived;

    public event Action<ChatSession>? SessionSelected;
    public event Action<Workspace>? NewChatInWorkspaceRequested;

    public WorkspaceListViewModel(
        IWorkspaceService workspaceService,
        ISessionService sessionService,
        IGitService gitService)
    {
        _workspaceService = workspaceService;
        _sessionService = sessionService;
        _gitService = gitService;

        _workspaceService.WorkspaceSaved += OnWorkspaceSaved;
        _sessionService.SessionSaved += OnSessionSaved;
    }

    partial void OnShowArchivedChanged(bool value)
    {
        _ = LoadAsync();
    }

    [RelayCommand]
    private async Task ArchiveSession(SessionItemViewModel? item)
    {
        if (item == null) return;

        item.Session.IsArchived = !item.Session.IsArchived;
        await _sessionService.SaveSessionAsync(item.Session);
        await LoadAsync();
    }

    public async Task LoadAsync()
    {
        var allWorkspaces = await _workspaceService.GetAllWorkspacesAsync();
        var allSessionsRaw = await _sessionService.GetAllSessionsAsync();
        var allSessions = ShowArchived ? allSessionsRaw : allSessionsRaw.Where(s => !s.IsArchived).ToList();

        Workspaces.Clear();
        UnassignedSessions.Clear();

        // Build root workspaces (no parent)
        var roots = allWorkspaces.Where(w => w.ParentWorkspaceId == null).ToList();
        foreach (var root in roots)
        {
            var vm = new WorkspaceItemViewModel(root);

            // Add worktrees as children
            var worktrees = allWorkspaces.Where(w => w.ParentWorkspaceId == root.Id).ToList();
            foreach (var wt in worktrees)
            {
                var wtVm = new WorkspaceItemViewModel(wt);
                var wtSessions = allSessions.Where(s => s.WorkspaceId == wt.Id).ToList();
                foreach (var s in wtSessions)
                    wtVm.Sessions.Add(new SessionItemViewModel(s));
                vm.Worktrees.Add(wtVm);
            }

            // Add sessions belonging to this workspace
            var rootSessions = allSessions.Where(s => s.WorkspaceId == root.Id).ToList();
            foreach (var s in rootSessions)
                vm.Sessions.Add(new SessionItemViewModel(s));

            Workspaces.Add(vm);
        }

        // Unassigned sessions (no workspace)
        var unassigned = allSessions.Where(s => s.WorkspaceId == null).ToList();
        foreach (var s in unassigned)
            UnassignedSessions.Add(new SessionItemViewModel(s));
    }

    partial void OnSelectedSessionChanged(SessionItemViewModel? value)
    {
        if (value != null)
            SessionSelected?.Invoke(value.Session);
    }

    [RelayCommand]
    private async Task AddWorkspace(string rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            return;

        await _workspaceService.CreateWorkspaceAsync(rootPath);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AddWorktree(WorkspaceItemViewModel? item)
    {
        // This command is triggered from the UI with a branch name dialog
        // For now, this is a placeholder - the actual branch selection happens in the View
        if (item == null || !item.IsGitRepo) return;
        // The view will call AddWorktreeWithBranch
    }

    public async Task AddWorktreeWithBranchAsync(WorkspaceItemViewModel workspace, string branchName, string? targetPath = null)
    {
        try
        {
            await _workspaceService.CreateWorktreeAsync(workspace.Workspace.Id, branchName, targetPath);
            await LoadAsync();
        }
        catch (Exception)
        {
            // Error handling will be done at the View level
            throw;
        }
    }

    [RelayCommand]
    private async Task DeleteWorkspace(WorkspaceItemViewModel? item)
    {
        if (item == null) return;

        await _workspaceService.DeleteWorkspaceAsync(item.Workspace.Id);

        // Move sessions to unassigned
        foreach (var session in item.Sessions)
        {
            session.Session.WorkspaceId = null;
            await _sessionService.SaveSessionAsync(session.Session);
        }

        await LoadAsync();
    }

    [RelayCommand]
    private void NewChatInWorkspace(WorkspaceItemViewModel? item)
    {
        if (item == null) return;
        NewChatInWorkspaceRequested?.Invoke(item.Workspace);
    }

    [RelayCommand]
    private async Task DeleteSession(SessionItemViewModel? item)
    {
        if (item == null) return;

        await _sessionService.DeleteSessionAsync(item.Session.Id);
        await LoadAsync();
    }

    public void SelectSession(SessionItemViewModel item)
    {
        SelectedSession = item;
    }

    private void OnWorkspaceSaved(Workspace workspace)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = LoadAsync());
    }

    private void OnSessionSaved(ChatSession session)
    {
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            // Update in-place if possible, or reload
            var found = false;

            // Check in workspaces
            foreach (var ws in Workspaces)
            {
                var existing = ws.Sessions.FirstOrDefault(s => s.Session.Id == session.Id);
                if (existing != null)
                {
                    var idx = ws.Sessions.IndexOf(existing);
                    ws.Sessions.RemoveAt(idx);
                    ws.Sessions.Insert(0, new SessionItemViewModel(session));
                    found = true;
                    break;
                }

                foreach (var wt in ws.Worktrees)
                {
                    existing = wt.Sessions.FirstOrDefault(s => s.Session.Id == session.Id);
                    if (existing != null)
                    {
                        var idx = wt.Sessions.IndexOf(existing);
                        wt.Sessions.RemoveAt(idx);
                        wt.Sessions.Insert(0, new SessionItemViewModel(session));
                        found = true;
                        break;
                    }
                }
                if (found) break;
            }

            if (!found)
            {
                // Check unassigned
                var existing = UnassignedSessions.FirstOrDefault(s => s.Session.Id == session.Id);
                if (existing != null)
                {
                    UnassignedSessions.Remove(existing);
                }

                if (session.WorkspaceId == null)
                {
                    UnassignedSessions.Insert(0, new SessionItemViewModel(session));
                }
                else
                {
                    // New session with workspace - need to place it correctly
                    var ws = Workspaces.FirstOrDefault(w => w.Workspace.Id == session.WorkspaceId);
                    if (ws != null)
                    {
                        ws.Sessions.Insert(0, new SessionItemViewModel(session));
                    }
                    else
                    {
                        // Check worktrees
                        foreach (var rootWs in Workspaces)
                        {
                            var wt = rootWs.Worktrees.FirstOrDefault(w => w.Workspace.Id == session.WorkspaceId);
                            if (wt != null)
                            {
                                wt.Sessions.Insert(0, new SessionItemViewModel(session));
                                break;
                            }
                        }
                    }
                }
            }
        });
    }
}
