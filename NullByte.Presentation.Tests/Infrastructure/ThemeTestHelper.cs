using System.Windows;

namespace NullByte.Presentation.Tests.Infrastructure;

internal static class ThemeTestHelper
{
    public const string ClassicTheme = "/NullByte;component/Interfaces/Classic/Resources/ClassicTheme.xaml";
    public const string ClassicLightTheme = "/NullByte;component/Interfaces/Classic/Resources/ClassicLightTheme.xaml";
    public const string EnhancedTheme = "/NullByte;component/Interfaces/Enhanced/Resources/EnhancedTheme.xaml";
    public const string EnhancedLightTheme = "/NullByte;component/Interfaces/Enhanced/Resources/EnhancedLightTheme.xaml";

    public static ResourceDictionary LoadTheme(string source) =>
        (ResourceDictionary)System.Windows.Application.LoadComponent(new Uri(source, UriKind.Relative));

    public static T WithTheme<T>(this T element, string source = EnhancedTheme)
        where T : FrameworkElement
    {
        element.Resources.MergedDictionaries.Add(LoadTheme(source));
        return element;
    }
}
