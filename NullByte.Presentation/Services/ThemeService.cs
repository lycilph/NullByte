using ControlzEx.Theming;
using System.Windows;

namespace NullByte.Presentation.Services;

public sealed class ThemeService : IThemeService
{
    private readonly Application application;

    public ThemeService() : this(Application.Current) { }

    public ThemeService(Application application)
    {
        this.application = application;
        CurrentTheme = AppTheme.Dark;
    }

    public AppTheme CurrentTheme { get; private set; }

    public void Apply(AppTheme theme)
    {
        theme = theme == AppTheme.Light ? AppTheme.Light : AppTheme.Dark;

        var themeName = theme == AppTheme.Light ? "Light.Green" : "Dark.Green";
        var themeFile = theme == AppTheme.Light ? "Light" : "Dark";
        ReplaceDictionary(
            "NullByte.Wpf.Resources;component/Themes/",
            $"pack://application:,,,/NullByte.Wpf.Resources;component/Themes/{themeFile}.xaml");
        ReplaceDictionary(
            "Resources/Themes/Nodify.",
            $"pack://application:,,,/NullByte;component/Resources/Themes/Nodify.{themeFile}.xaml");

        ThemeManager.Current.ChangeTheme(application, themeName);
        CurrentTheme = theme;
    }

    private void ReplaceDictionary(string sourceMarker, string sourceUri)
    {
        var dictionaries = application.Resources.MergedDictionaries;
        var existing = dictionaries.FirstOrDefault(dictionary =>
            dictionary.Source?.OriginalString.Contains(sourceMarker, StringComparison.OrdinalIgnoreCase) == true);

        var replacement = new ResourceDictionary { Source = new Uri(sourceUri, UriKind.Absolute) };
        if (existing is null)
        {
            dictionaries.Add(replacement);
            return;
        }

        dictionaries[dictionaries.IndexOf(existing)] = replacement;
    }
}
