using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace ClaudeGui.Converters;

/// <summary>
/// Converts a boolean (IsSelected) to a highlight brush for option buttons.
/// </summary>
public class BoolToSelectedBrushConverter : IValueConverter
{
    public static readonly BoolToSelectedBrushConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isSelected && isSelected)
        {
            // Selected: accent blue with more opacity
            return new SolidColorBrush(Color.FromArgb(80, 91, 155, 213));
        }

        // Not selected: transparent
        return new SolidColorBrush(Color.FromArgb(20, 128, 128, 128));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
