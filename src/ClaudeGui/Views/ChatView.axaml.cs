using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ClaudeGui.ViewModels;

namespace ClaudeGui.Views;

public partial class ChatView : UserControl
{
    public ChatView()
    {
        InitializeComponent();
        InputTextBox.AddHandler(KeyDownEvent, OnInputKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
                return;  // Shift+Enter → 줄바꿈 허용

            e.Handled = true;  // Enter → 줄바꿈 방지
            if (DataContext is ChatViewModel vm && vm.SendMessageCommand.CanExecute(null))
                vm.SendMessageCommand.Execute(null);
        }
    }

    private async void OnSelectFolderClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel == null) return;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "작업 폴더 선택",
            AllowMultiple = false
        });

        if (folders.Count > 0 && DataContext is ChatViewModel vm)
        {
            var path = folders[0].Path.LocalPath;
            vm.SetWorkingDirectory(path);
        }
    }

    private void OnRecentDirectorySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ListBox listBox && listBox.SelectedItem is string path && DataContext is ChatViewModel vm)
        {
            vm.SetWorkingDirectory(path);
            listBox.SelectedItem = null;
        }
    }
}
