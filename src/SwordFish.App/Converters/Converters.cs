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

/// <summary>
/// Maps health impact, finding severity, a "healthy" flag or a score to the theme's status colours
/// (green, amber, red), so they match light and dark mode. With ConverterParameter "error", a bool
/// means "is an error" instead of "is healthy".
/// </summary>
public sealed class StatusBrushConverter : IValueConverter
{
    private enum Level { Good, Warn, Bad, Neutral }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => Brush(value switch
    {
        HealthImpact.Good => Level.Good,
        HealthImpact.Minor => Level.Warn,
        HealthImpact.Major => Level.Bad,
        FindingSeverity.Medium => Level.Bad,
        FindingSeverity.Low => Level.Warn,
        FindingSeverity.Info => Level.Neutral,
        bool b when parameter is "error" => b ? Level.Bad : Level.Good,
        bool b => b ? Level.Good : Level.Warn,
        int score => score >= 75 ? Level.Good : score >= 55 ? Level.Warn : Level.Bad,
        _ => Level.Neutral,
    });

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static Brush Brush(Level level)
    {
        var (key, fallback) = level switch
        {
            Level.Good => ("SystemFillColorSuccessBrush", Color.FromRgb(0x0F, 0x7B, 0x0F)),
            Level.Warn => ("SystemFillColorCautionBrush", Color.FromRgb(0x9D, 0x5D, 0x00)),
            Level.Bad => ("SystemFillColorCriticalBrush", Color.FromRgb(0xC4, 0x2B, 0x1C)),
            _ => ("TextFillColorSecondaryBrush", Color.FromRgb(0x80, 0x80, 0x80)),
        };
        return Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
    }
}

/// <summary>Segoe Fluent Icons glyph for a status: check mark, warning or error.</summary>
public sealed class StatusGlyphConverter : IValueConverter
{
    private const string Check = "\uE73E";
    private const string Warning = "\uE7BA";
    private const string Error = "\uEA39";
    private const string Info = "\uE946";

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        HealthImpact.Good => Check,
        HealthImpact.Minor => Warning,
        HealthImpact.Major => Error,
        FindingSeverity.Medium => Error,
        FindingSeverity.Low => Warning,
        FindingSeverity.Info => Info,
        true => Error,   // MessageIsError
        false => Check,
        _ => Info,
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class NotConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

/// <summary>Visible only when the value is 0, for "nothing here yet" rows.</summary>
public sealed class ZeroToVisibleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is 0 ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
