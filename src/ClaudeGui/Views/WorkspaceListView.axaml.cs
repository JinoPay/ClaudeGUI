using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using ClaudeGui.ViewModels;

namespace ClaudeGui.Views;

public partial class WorkspaceListView : UserControl
{
    // Drag-and-drop state
    private Point _dragStartPoint;
    private bool _isDragging;
    private SessionItemViewModel? _draggedSession;
    private const double DragDeadZone = 10;

    public WorkspaceListView()
    {
        InitializeComponent();

        // Register DragDrop handlers at the UserControl level — they'll fire for any
        // child Border with DragDrop.AllowDrop="True"
        AddHandler(DragDrop.DragOverEvent, OnWorkspaceDragOver);
        AddHandler(DragDrop.DragLeaveEvent, OnWorkspaceDragLeave);
        AddHandler(DragDrop.DropEvent, OnWorkspaceDrop);
    }

    private async void OnAddWorkspaceClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null || DataContext is not WorkspaceListViewModel vm) return;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "워크스페이스 폴더 선택",
            AllowMultiple = false
        });

        if (folders.Count > 0)
        {
            var path = folders[0].Path.LocalPath;
            await vm.AddWorkspaceCommand.ExecuteAsync(path);
        }
    }

    private async void OnAddWorktreeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem) return;
        if (DataContext is not WorkspaceListViewModel vm) return;

        var workspace = FindWorkspaceFromMenuItem(menuItem);
        if (workspace == null || !workspace.IsGitRepo) return;

        var dialog = new Window
        {
            Title = "워크트리 추가 - 브랜치 선택",
            Width = 400,
            Height = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var gitService = GetGitService();
        if (gitService == null) return;

        var branches = await gitService.GetBranchesAsync(workspace.Workspace.RootPath);
        if (branches.Count == 0)
        {
            dialog.Close();
            return;
        }

        var listBox = new ListBox
        {
            ItemsSource = branches,
            Margin = new Avalonia.Thickness(8)
        };

        var okButton = new Button
        {
            Content = "추가",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Margin = new Avalonia.Thickness(8),
            Padding = new Avalonia.Thickness(16, 6),
            Classes = { "accent" }
        };

        var cancelButton = new Button
        {
            Content = "취소",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Margin = new Avalonia.Thickness(0, 8, 8, 8),
            Padding = new Avalonia.Thickness(16, 6)
        };

        var buttonPanel = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Children = { cancelButton, okButton }
        };

        var panel = new DockPanel();
        DockPanel.SetDock(buttonPanel, Avalonia.Controls.Dock.Bottom);
        panel.Children.Add(buttonPanel);
        panel.Children.Add(listBox);

        dialog.Content = panel;

        string? selectedBranch = null;

        okButton.Click += (_, _) =>
        {
            selectedBranch = listBox.SelectedItem as string;
            dialog.Close();
        };

        cancelButton.Click += (_, _) => dialog.Close();

        var owner = TopLevel.GetTopLevel(this) as Window;
        if (owner != null)
            await dialog.ShowDialog(owner);

        if (!string.IsNullOrEmpty(selectedBranch))
        {
            try
            {
                await vm.AddWorktreeWithBranchAsync(workspace, selectedBranch);
            }
            catch (Exception ex)
            {
                var errorDialog = new Window
                {
                    Title = "오류",
                    Width = 400,
                    Height = 150,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Content = new TextBlock
                    {
                        Text = ex.Message,
                        TextWrapping = Avalonia.Media.TextWrapping.Wrap,
                        Margin = new Avalonia.Thickness(16)
                    }
                };
                if (owner != null)
                    await errorDialog.ShowDialog(owner);
            }
        }
    }

    private void OnSessionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is SessionItemViewModel sessionItem
            && DataContext is WorkspaceListViewModel vm)
        {
            vm.SelectSession(sessionItem);
        }
    }

    private async void OnArchiveSessionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem) return;
        if (DataContext is not WorkspaceListViewModel vm) return;

        var sessionItem = FindSessionFromMenuItem(menuItem);
        if (sessionItem != null)
        {
            await vm.ArchiveSessionCommand.ExecuteAsync(sessionItem);
        }
    }

    private async void OnDeleteSessionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem) return;
        if (DataContext is not WorkspaceListViewModel vm) return;

        var sessionItem = FindSessionFromMenuItem(menuItem);
        if (sessionItem != null)
        {
            await vm.DeleteSessionCommand.ExecuteAsync(sessionItem);
        }
    }

    private async void OnDeleteWorktreeClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not MenuItem menuItem) return;
        if (DataContext is not WorkspaceListViewModel vm) return;

        var workspace = FindWorkspaceFromMenuItem(menuItem);
        if (workspace != null)
        {
            await vm.DeleteWorkspaceCommand.ExecuteAsync(workspace);
        }
    }

    // === Drag-and-Drop: Session PointerPressed/Moved ===

    private void OnSessionPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Button button && button.DataContext is SessionItemViewModel session)
        {
            _dragStartPoint = e.GetPosition(this);
            _isDragging = false;
            _draggedSession = session;
        }
    }

    private async void OnSessionPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_draggedSession == null || _isDragging) return;

        var currentPos = e.GetPosition(this);
        var delta = currentPos - _dragStartPoint;

        // Dead zone to avoid accidental drags
        if (Math.Abs(delta.X) > DragDeadZone || Math.Abs(delta.Y) > DragDeadZone)
        {
            _isDragging = true;

            var data = new DataObject();
            data.Set("SessionItem", _draggedSession);

            await DragDrop.DoDragDrop(e, data, DragDropEffects.Move);

            _isDragging = false;
            _draggedSession = null;
        }
    }

    // === Drag-and-Drop: Workspace drop handlers ===

    private void OnWorkspaceDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = DragDropEffects.None;

        if (!e.Data.Contains("SessionItem")) return;

        var session = e.Data.Get("SessionItem") as SessionItemViewModel;
        if (session == null) return;

        // Find target workspace from the visual tree
        var targetWorkspace = FindWorkspaceFromVisualSource(e.Source as Control);
        if (targetWorkspace == null) return;

        // Don't allow drop to same workspace
        if (session.Session.WorkspaceId == targetWorkspace.Workspace.Id)
            return;

        e.DragEffects = DragDropEffects.Move;
    }

    private void OnWorkspaceDragLeave(object? sender, DragEventArgs e)
    {
        // No visual feedback needed - Avalonia handles cursor changes
    }

    private async void OnWorkspaceDrop(object? sender, DragEventArgs e)
    {
        if (!e.Data.Contains("SessionItem")) return;
        if (DataContext is not WorkspaceListViewModel vm) return;

        var session = e.Data.Get("SessionItem") as SessionItemViewModel;
        var targetWorkspace = FindWorkspaceFromVisualSource(e.Source as Control);

        if (session != null && targetWorkspace != null)
        {
            await vm.MoveSessionToWorkspaceAsync(session, targetWorkspace);
        }
    }

    /// <summary>
    /// Walk up the visual tree from the drop target to find a WorkspaceItemViewModel in the DataContext.
    /// </summary>
    private static WorkspaceItemViewModel? FindWorkspaceFromVisualSource(Control? control)
    {
        while (control != null)
        {
            if (control.DataContext is WorkspaceItemViewModel ws)
                return ws;
            control = control.Parent as Control;
        }
        return null;
    }

    private static WorkspaceItemViewModel? FindWorkspaceFromMenuItem(MenuItem menuItem)
    {
        if (menuItem.Parent is ContextMenu contextMenu && contextMenu.DataContext is WorkspaceItemViewModel wsVm)
            return wsVm;
        return null;
    }

    private static SessionItemViewModel? FindSessionFromMenuItem(MenuItem menuItem)
    {
        if (menuItem.Parent is ContextMenu contextMenu && contextMenu.DataContext is SessionItemViewModel sVm)
            return sVm;
        return null;
    }

    private static Services.IGitService? GetGitService()
    {
        return App.Services?.GetService(typeof(Services.IGitService)) as Services.IGitService;
    }
}
