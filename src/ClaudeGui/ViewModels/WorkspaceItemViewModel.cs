using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using ClaudeGui.Models;

namespace ClaudeGui.ViewModels;

public partial class WorkspaceItemViewModel : ViewModelBase
{
    public Workspace Workspace { get; }

    [ObservableProperty]
    private ObservableCollection<WorkspaceItemViewModel> _worktrees = new();

    [ObservableProperty]
    private ObservableCollection<SessionItemViewModel> _sessions = new();

    [ObservableProperty]
    private bool _isExpanded = true;

    public string Name => Workspace.Name;
    public string EffectivePath => Workspace.WorktreePath ?? Workspace.RootPath;
    public bool IsWorktree => Workspace.ParentWorkspaceId != null;
    public bool IsGitRepo => Workspace.IsGitRepo;
    public string? GitBranch => Workspace.GitBranch;
    public bool IsPathValid => Directory.Exists(EffectivePath);

    public string DisplayIcon => IsWorktree ? "\U0001f33f" : "\U0001f4c1";
    public string DisplayName => GitBranch != null && IsWorktree ? $"{Name}" : Name;
    public string PathDisplay => EffectivePath;

    public WorkspaceItemViewModel(Workspace workspace)
    {
        Workspace = workspace;
    }
}
