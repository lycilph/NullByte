using System.Globalization;
using System.Windows.Data;

namespace NullByte.Converters;

/// <summary>Compares an entry ID with the currently selected SYSTEM entry ID.</summary>
public sealed class DialogueEntrySelectionConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2 || values[0] is not string entryId || values[1] is not string selectedEntryId)
            return false;

        return string.Equals(entryId, selectedEntryId, StringComparison.Ordinal);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
