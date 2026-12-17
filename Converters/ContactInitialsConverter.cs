using System.Globalization;

namespace UltimateManager.Converters;

public sealed class ContactInitialsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string fullName || string.IsNullOrWhiteSpace(fullName))
            return "•";

        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length switch
        {
            0 => "•",
            1 => parts[0][..1].ToUpper(culture),
            _ => $"{parts[0][..1]}{parts[^1][..1]}".ToUpper(culture)
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}