namespace NullByte.Presentation.Services;

/// <summary>
/// Autosave status plus controls for applying the user's current autosave preferences.
/// </summary>
public interface IAutosaveControl : IAutosaveStatus
{
    void Configure(bool enablePeriodicAutosave, bool saveOnShutdown);
}
