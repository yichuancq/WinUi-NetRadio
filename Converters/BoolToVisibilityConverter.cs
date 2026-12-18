using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace WinUi_NetRadio.Converters;

/// <summary>布尔值与 Visibility 互转；ConverterParameter=Inverse 时反转结果。</summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var isVisible = value is true;
        if (string.Equals(parameter as string, "Inverse", StringComparison.OrdinalIgnoreCase))
        {
            isVisible = !isVisible;
        }

        return isVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        var result = value is Visibility.Visible;
        return string.Equals(parameter as string, "Inverse", StringComparison.OrdinalIgnoreCase) ? !result : result;
    }
}
