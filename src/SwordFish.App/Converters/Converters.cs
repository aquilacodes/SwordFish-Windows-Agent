using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using SwordFish.Core.Health;
using SwordFish.Core.Models;

namespace SwordFish.App.Converters;

public static class Format
{
    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static string Bytes(long bytes)
    {
        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        return unit == 0 ? $"{bytes} B" : $"{value:0.#} {Units[unit]}";
    }

    public static string Duration(TimeSpan span) =>
        span.TotalDays >= 1 ? $"{(int)span.TotalDays}d {span.Hours}h" : $"{span.Hours}h {span.Minutes}m";
}

public sealed class BytesConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is long l ? Format.Bytes(l) : value is int i ? Format.Bytes(i) : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Collapses null, empty strings and zero.</summary>
public sealed class NullToCollapsedConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null or string { Length: 0 } or 0 ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Maps health impact, finding severity, a nullable "exists" flag or a score to a status colour.</summary>
public sealed class StatusBrushConverter : IValueConverter
{
    public static readonly SolidColorBrush Good = Freeze(Color.FromRgb(0x0F, 0x9D, 0x58));
    public static readonly SolidColorBrush Warn = Freeze(Color.FromRgb(0xE3, 0x8F, 0x00));
    public static readonly SolidColorBrush Bad = Freeze(Color.FromRgb(0xD1, 0x34, 0x38));
    public static readonly SolidColorBrush Neutral = Freeze(Color.FromRgb(0x8A, 0x8A, 0x8A));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        HealthImpact.Good => Good,
        HealthImpact.Minor => Warn,
        HealthImpact.Major => Bad,
        FindingSeverity.Medium => Bad,
        FindingSeverity.Low => Warn,
        FindingSeverity.Info => Neutral,
        bool b => b ? Good : Bad,
        int score => score >= 75 ? Good : score >= 55 ? Warn : Bad,
        _ => Neutral,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static SolidColorBrush Freeze(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

public sealed class NotConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

public sealed class UndoneTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? " · undone" : "";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
