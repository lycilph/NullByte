using System.Globalization;
using System.Windows.Data;

namespace NullByte.Converters;

/// <summary>Inverts a boolean value for two-way bindings (for example a paired toggle).</summary>
public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not true;
}
