using System.Windows;
using ControlzEx.Theming;

namespace NullByte.Services;

public sealed class ThemeService : IThemeService
{
    private const string PaletteDictionaryMarker = "Resources/Themes/";
    private readonly Application application;
    private Window? window;

    public ThemeService()
        : this(Application.Current)
    {
    }

    public ThemeService(Application application)
    {
        this.application = application;
        CurrentTheme = AppTheme.Dark;
    }

    public AppTheme CurrentTheme { get; private set; }

    public void SetWindow(Window window) => this.window = window;

    public void Apply(AppTheme theme)
    {
        theme = theme == AppTheme.Light ? AppTheme.Light : AppTheme.Dark;

        var themeName = theme == AppTheme.Light ? "Light.Green" : "Dark.Green";
        ReplacePaletteDictionary(theme);

        // Once the shell exists, scope MahApps' theme to that window only.
        // Before then, use the application scope as a fallback.
        if (window is not null)
        {
            ThemeManager.Current.ChangeTheme(window, themeName);
        }
        else
        {
            ThemeManager.Current.ChangeTheme(application, themeName);
        }

        CurrentTheme = theme;
    }

    private void ReplacePaletteDictionary(AppTheme theme)
    {
        var dictionaries = application.Resources.MergedDictionaries;
        var existing = dictionaries.FirstOrDefault(dictionary =>
            dictionary.Source?.OriginalString.Contains(PaletteDictionaryMarker, StringComparison.OrdinalIgnoreCase) == true);

        var palette = new ResourceDictionary
        {
            Source = new Uri(
                theme == AppTheme.Light
                    ? "pack://application:,,,/NullByte;component/Resources/Themes/Light.xaml"
                    : "pack://application:,,,/NullByte;component/Resources/Themes/Dark.xaml",
                UriKind.Absolute)
        };

        if (existing is null)
        {
            dictionaries.Add(palette);
            return;
        }

        var index = dictionaries.IndexOf(existing);
        dictionaries[index] = palette;
    }
}
