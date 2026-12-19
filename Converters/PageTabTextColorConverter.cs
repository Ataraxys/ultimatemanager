using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace UltimateManager.Converters;

public sealed class PageTabTextColorConverter : IMultiValueConverter
{
    public object Convert(IList<object> values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        if (values.Count < 2 || values[0] is not Guid pageId || values[1] is not Guid selectedPageId)
            return Application.Current?.RequestedTheme == AppTheme.Dark ? Colors.White : Color.FromArgb("#475569");

        if (pageId == selectedPageId)
            return Application.Current?.RequestedTheme == AppTheme.Dark ? Colors.White : Color.FromArgb("#173F83");

        return Application.Current?.RequestedTheme == AppTheme.Dark ? Color.FromArgb("#D1D5DB") : Color.FromArgb("#475569");
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture)
        => throw new NotSupportedException();
}
