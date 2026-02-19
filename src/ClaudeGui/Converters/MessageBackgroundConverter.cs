using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace ClaudeGui.Converters;

public class MessageBackgroundConverter : IValueConverter
{
    public static readonly MessageBackgroundConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isUser && isUser)
        {
            return new SolidColorBrush(Color.FromArgb(30, 100, 149, 237));
        }

        return new SolidColorBrush(Color.FromArgb(15, 128, 128, 128));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
