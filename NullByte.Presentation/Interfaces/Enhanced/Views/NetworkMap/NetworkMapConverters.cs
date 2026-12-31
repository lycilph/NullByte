using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace NullByte.Presentation.Interfaces.Enhanced.Views.NetworkMap;

public sealed class NetworkMapInverseBooleanConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not true;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not true;
}

public sealed class NetworkMapInverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Collapsed or Visibility.Hidden;
}

public sealed class NetworkMapPointConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is NetworkMapPoint point ? new Point(point.X, point.Y) : default(Point);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Point point ? new NetworkMapPoint(point.X, point.Y) : default(NetworkMapPoint);
}
