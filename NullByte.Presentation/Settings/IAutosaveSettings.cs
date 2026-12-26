namespace NullByte.Presentation.Settings;

public sealed record AutosaveSettingsResult(bool IsSuccess, string? Message = null)
{
    public static AutosaveSettingsResult Success() => new(true);

    public static AutosaveSettingsResult Rejected(string message) => new(false, message);
}

public interface IAutosaveSettings
{
    bool AutosaveEnabled { get; }

    bool SaveOnCloseAndLoadOnStart { get; }

    event Action? Changed;

    Task<AutosaveSettingsResult> SetAutosaveEnabledAsync(bool enabled);

    Task<AutosaveSettingsResult> SetSaveOnCloseAndLoadOnStartAsync(bool enabled);
}
