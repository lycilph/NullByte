using NullByte.Presentation.ContentEditor.Graphs;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace NullByte.Presentation.Shared.Controls;

public sealed class ContentGraphPointConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is ContentGraphPoint point ? new Point(point.X, point.Y) : default(Point);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is Point point ? new ContentGraphPoint(point.X, point.Y) : default(ContentGraphPoint);
}
