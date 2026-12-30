using NullByte.Core.Gameplay.Chronicle;
using System.Globalization;
using System.Windows.Data;

namespace NullByte.Presentation.Interfaces.Enhanced.Views;

public sealed class DialogueSelectionConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length == 2 &&
        values[0] is DialogueEntrySummaryQueryResult entry &&
        values[1] is DialogueEntrySummaryQueryResult selected &&
        entry.Id == selected.Id;

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
