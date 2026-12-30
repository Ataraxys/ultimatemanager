using System.Globalization;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace UltimateManager.Converters;

internal static class TagBubbleColor
{
    public static Color Create(string? tag, bool foreground)
    {
        var hash = 2166136261u;
        foreach (var character in (tag ?? string.Empty).Trim().ToUpperInvariant())
        {
            hash ^= character;
            hash *= 16777619u;
        }

        var hue = (hash % 360) / 360d;
        var isDark = Application.Current?.RequestedTheme == AppTheme.Dark;
        var lightness = foreground
            ? (isDark ? 0.84 : 0.30)
            : (isDark ? 0.25 : 0.91);
        var saturation = isDark ? 0.48 : 0.55;
        return Color.FromHsla(hue, saturation, lightness);
    }
}

public sealed class TagBubbleBackgroundConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        TagBubbleColor.Create(value as string, foreground: false);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class TagBubbleTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        TagBubbleColor.Create(value as string, foreground: true);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}