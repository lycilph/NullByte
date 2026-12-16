using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace NullByte.Converters;

/// <summary>Inverts a boolean for visibility: true collapses, false shows.</summary>
public sealed class InverseBooleanToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is Visibility.Visible ? false : value is Visibility.Collapsed ? true : Binding.DoNothing;
}
