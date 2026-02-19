using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ClaudeGui.ViewModels;

namespace ClaudeGui.Views;

public partial class WorkspaceListView : UserControl
{
    public WorkspaceListView()
    {
        InitializeComponent();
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

        // Find the WorkspaceItemViewModel from the DataContext of the context menu's target
        var workspace = FindWorkspaceFromMenuItem(menuItem);
        if (workspace == null || !workspace.IsGitRepo) return;

        // Show a simple dialog to pick a branch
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
                // Show error (simple approach)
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

        // The DataContext of the MenuItem's parent Button has the SessionItemViewModel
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

    private static WorkspaceItemViewModel? FindWorkspaceFromMenuItem(MenuItem menuItem)
    {
        // Walk up the visual tree to find the DataContext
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
