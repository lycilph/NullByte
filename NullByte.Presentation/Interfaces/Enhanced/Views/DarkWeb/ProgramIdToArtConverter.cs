using System.Globalization;
using System.IO;
using System.Windows.Data;
using System.Windows.Media.Imaging;

namespace NullByte.Presentation.Interfaces.Enhanced.Views.DarkWeb;

public sealed class ProgramIdToArtConverter : IValueConverter
{
    private const string ResourcePrefix = "pack://application:,,,/NullByte;component/Interfaces/Enhanced/Resources/Programs/";
    private static readonly Dictionary<string, BitmapImage?> Cache = new(StringComparer.OrdinalIgnoreCase);

    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not string id || string.IsNullOrWhiteSpace(id))
            return null;

        lock (Cache)
        {
            if (Cache.TryGetValue(id, out var cached))
                return cached;

            var image = Load(id);
            Cache[id] = image;
            return image;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static BitmapImage? Load(string id)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(
                ResourcePrefix + Uri.EscapeDataString(id) + ".png",
                UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception exception) when (exception is IOException
            or NotSupportedException
            or UriFormatException
            or ArgumentException)
        {
            return null;
        }
    }
}
