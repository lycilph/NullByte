namespace NullByte.Presentation.Application.Theme;

public enum AppTheme
{
    Dark,
    Light
}

public static class ThemeKinds
{
    public const string Dark = "dark";
    public const string Light = "light";

    public static string ToPreference(AppTheme theme) => theme switch
    {
        AppTheme.Light => Light,
        _ => Dark
    };

    public static string ToDisplayName(AppTheme theme) => theme switch
    {
        AppTheme.Light => "Light",
        _ => "Dark"
    };

    public static bool TryParse(string? value, out AppTheme theme)
    {
        var normalized = value?.Trim();
        if (string.Equals(normalized, Dark, StringComparison.OrdinalIgnoreCase))
        {
            theme = AppTheme.Dark;
            return true;
        }

        if (string.Equals(normalized, Light, StringComparison.OrdinalIgnoreCase))
        {
            theme = AppTheme.Light;
            return true;
        }

        theme = AppTheme.Dark;
        return false;
    }

    public static AppTheme ParseOrDefault(string? value) =>
        TryParse(value, out var theme) ? theme : AppTheme.Dark;
}
