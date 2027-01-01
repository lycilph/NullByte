using NullByte.Presentation.ContentEditor.Graph;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace NullByte.Presentation.Shared.Controls;

public sealed class UnlockGraphPointConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is UnlockGraphPoint point ? new Point(point.X, point.Y) : default(Point);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Point point ? new UnlockGraphPoint(point.X, point.Y) : default(UnlockGraphPoint);
}

public sealed class UnlockGraphInverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Visibility.Collapsed or Visibility.Hidden;
}
