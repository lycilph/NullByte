using System.Windows;
using MahApps.Metro.Theming;

namespace NullByte.Services;

public sealed class ThemeService : IThemeService
{
    private const string PaletteDictionaryMarker = "/Resources/Themes/";
    private readonly Application application;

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

    public void Apply(AppTheme theme)
    {
        var themeName = theme == AppTheme.Light ? "Light.Green" : "Dark.Green";
        ThemeManager.Current.ChangeTheme(application, themeName);
        ReplacePaletteDictionary(theme);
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
                    ? "Resources/Themes/Light.xaml"
                    : "Resources/Themes/Dark.xaml",
                UriKind.Relative)
        };

        if (existing is null)
            dictionaries.Add(palette);
        else
        {
            var index = dictionaries.IndexOf(existing);
            dictionaries[index] = palette;
        }
    }
}
