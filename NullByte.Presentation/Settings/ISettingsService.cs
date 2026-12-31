using NullByte.Presentation.Application.Theme;

namespace NullByte.Presentation.Settings;

public interface ISettingsService
{
    PresentationSettings Load();

    void Save(PresentationSettings settings);

    PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update);

    AppTheme Theme { get; }

    bool AutosaveEnabled { get; }

    bool SaveOnCloseAndLoadOnStart { get; }

    bool SkipStartupAnimation { get; }

    event Action? Changed;

    Task SetThemeAsync(AppTheme theme);

    Task SetAutosaveEnabledAsync(bool enabled);

    Task SetSaveOnCloseAndLoadOnStartAsync(bool enabled);

    Task SetSkipStartupAnimationAsync(bool enabled);
}
