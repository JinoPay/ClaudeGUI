using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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
}
