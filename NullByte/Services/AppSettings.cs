namespace NullByte.Services;

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public bool ShowStartupAnimation { get; set; } = true;
}
