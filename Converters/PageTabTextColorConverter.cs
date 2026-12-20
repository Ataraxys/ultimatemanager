using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace UltimateManager.Converters;

public sealed class PageTabTextColorConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        var isDarkTheme = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
        if (values.Length < 2 || values[0] is not Guid pageId || values[1] is not Guid selectedPageId)
            return isDarkTheme ? Colors.White : Color.FromArgb("#475569");

        if (pageId == selectedPageId)
            return isDarkTheme ? Colors.White : Color.FromArgb("#173F83");

        return isDarkTheme ? Color.FromArgb("#D1D5DB") : Color.FromArgb("#475569");
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture)
        => throw new NotSupportedException();
}
