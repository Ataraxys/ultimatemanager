using Microsoft.Maui.Controls;
using Microsoft.Maui.Graphics;

namespace UltimateManager.Converters;

public sealed class PageTabBackgroundConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, System.Globalization.CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not Guid pageId || values[1] is not Guid selectedPageId || pageId != selectedPageId)
            return Colors.Transparent;

        return Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark
            ? Color.FromArgb("#29466F")
            : Color.FromArgb("#DCE8FF");
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, System.Globalization.CultureInfo culture)
        => throw new NotSupportedException();
}
