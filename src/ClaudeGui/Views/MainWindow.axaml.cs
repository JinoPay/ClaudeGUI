using Avalonia.Controls;
using Avalonia.Input;
using ClaudeGui.ViewModels;

namespace ClaudeGui.Views;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);

        if (DataContext is not MainWindowViewModel vm)
            return;

        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            switch (e.Key)
            {
                case Key.N:
                    vm.NewChatCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.OemComma:
                    vm.OpenSettingsCommand.Execute(null);
                    e.Handled = true;
                    break;
                case Key.L:
                    vm.ToggleSidebarCommand.Execute(null);
                    e.Handled = true;
                    break;
            }
        }
        else if (e.Key == Key.Escape)
        {
            if (vm.CurrentPage is ChatViewModel chatVm && chatVm.IsProcessing)
            {
                chatVm.CancelGenerationCommand.Execute(null);
                e.Handled = true;
            }
        }
    }
}
