using System.Collections.Specialized;
using Avalonia.Controls;

namespace ClaudeGui.Views;

public partial class DebugLogView : UserControl
{
    public DebugLogView()
    {
        InitializeComponent();
    }

    protected override void OnLoaded(Avalonia.Interactivity.RoutedEventArgs e)
    {
        base.OnLoaded(e);

        // Auto-scroll to bottom when new entries are added
        if (LogListBox?.ItemsSource is INotifyCollectionChanged collection)
        {
            collection.CollectionChanged += (_, _) =>
            {
                if (LogListBox.ItemCount > 0)
                    LogListBox.ScrollIntoView(LogListBox.ItemCount - 1);
            };
        }
    }
}
