namespace NullByte.Presentation.Services;

public sealed class AppSettings
{
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public bool ShowStartupAnimation { get; set; } = true;
    public bool EnablePeriodicAutosave { get; set; } = true;
    public bool SaveAndRestoreOnStartupShutdown { get; set; } = true;
    public bool StartExternalIntegrationOnStartup { get; set; }
    public double GameSpeedMultiplier { get; set; } = 1.0;
}
