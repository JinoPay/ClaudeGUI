using Avalonia;
using Avalonia.Controls;

namespace ClaudeGui.Controls;

public class AutoScrollBehavior : AvaloniaObject
{
    public static readonly AttachedProperty<bool> AutoScrollProperty =
        AvaloniaProperty.RegisterAttached<AutoScrollBehavior, ScrollViewer, bool>(
            "AutoScroll", defaultValue: false);

    static AutoScrollBehavior()
    {
        AutoScrollProperty.Changed.AddClassHandler<ScrollViewer>(OnAutoScrollChanged);
    }

    public static bool GetAutoScroll(ScrollViewer scrollViewer) =>
        scrollViewer.GetValue(AutoScrollProperty);

    public static void SetAutoScroll(ScrollViewer scrollViewer, bool value) =>
        scrollViewer.SetValue(AutoScrollProperty, value);

    private static void OnAutoScrollChanged(ScrollViewer scrollViewer, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.NewValue is true)
        {
            scrollViewer.ScrollChanged += OnScrollChanged;
        }
        else
        {
            scrollViewer.ScrollChanged -= OnScrollChanged;
        }
    }

    private static void OnScrollChanged(object? sender, ScrollChangedEventArgs e)
    {
        if (sender is ScrollViewer scrollViewer)
        {
            if (e.ExtentDelta.Y > 0)
            {
                scrollViewer.ScrollToEnd();
            }
        }
    }
}
