using System.IO;
using System.Text.Json;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;

namespace NullByte.Presentation.Settings;

/// <summary>
/// Presentation-only settings adapter stored separately from gameplay save snapshots.
/// Writes are atomic and missing/unreadable/invalid files safely default to classic.
/// All read-modify-write updates are serialized and preserve unrelated preferences.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    public const string FileName = "settings.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string filePath;
    private readonly Lock gate = new();
    private Task writeTail = Task.CompletedTask;
    private PresentationSettings current;

    public SettingsService()
        : this(DefaultFilePath)
    {
    }

    public SettingsService(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        this.filePath = filePath;
        current = LoadCore();
    }

    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NullByte",
        FileName);

    public AppTheme Theme
    {
        get
        {
            lock (gate)
                return ThemeKinds.ParseOrDefault(current.Theme);
        }
    }

    public bool AutosaveEnabled
    {
        get
        {
            lock (gate)
                return current.AutosaveEnabled;
        }
    }

    public bool SaveOnCloseAndLoadOnStart
    {
        get
        {
            lock (gate)
                return current.SaveOnCloseAndLoadOnStart;
        }
    }

    public bool SkipStartupAnimation
    {
        get
        {
            lock (gate)
                return current.SkipStartupAnimation;
        }
    }

    public event Action? Changed;

    public PresentationSettings Load()
    {
        lock (gate)
            return current;
    }

    public void Save(PresentationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (gate)
        {
            var normalized = Normalize(settings);
            WriteCore(normalized);
            current = normalized;
        }

        RaiseChanged();
    }

    public PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);

        PresentationSettings updated;
        lock (gate)
        {
            updated = Normalize(update(current));
            WriteCore(updated);
            current = updated;
        }

        RaiseChanged();
        return updated;
    }

    public Task SetThemeAsync(AppTheme theme) =>
        EnqueueUpdate(settings => settings with { Theme = ThemeKinds.ToPreference(theme) });

    public Task SetAutosaveEnabledAsync(bool enabled) =>
        EnqueueUpdate(settings => settings with { AutosaveEnabled = enabled });

    public Task SetSaveOnCloseAndLoadOnStartAsync(bool enabled) =>
        EnqueueUpdate(settings => settings with { SaveOnCloseAndLoadOnStart = enabled });

    public Task SetSkipStartupAnimationAsync(bool enabled) =>
        EnqueueUpdate(settings => settings with { SkipStartupAnimation = enabled });

    private Task EnqueueUpdate(Func<PresentationSettings, PresentationSettings> update)
    {
        lock (gate)
        {
            var previous = writeTail;
            writeTail = previous.ContinueWith(
                _ => Update(update),
                CancellationToken.None,
                TaskContinuationOptions.None,
                TaskScheduler.Default);
            return writeTail;
        }
    }

    private PresentationSettings LoadCore()
    {
        if (!File.Exists(filePath))
            return new PresentationSettings();

        try
        {
            var settings = JsonSerializer.Deserialize<PresentationSettings>(
                File.ReadAllText(filePath),
                JsonOptions);
            if (settings is null)
                return new PresentationSettings();
            return Normalize(settings);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new PresentationSettings();
        }
    }

    private void WriteCore(PresentationSettings settings)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var temporaryPath = $"{filePath}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, JsonOptions));
            File.Move(temporaryPath, filePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private static PresentationSettings Normalize(PresentationSettings settings) => new()
    {
        Interface = InterfaceKinds.ToPreference(InterfaceKinds.ParseOrDefault(settings.Interface)),
        Theme = ThemeKinds.ToPreference(ThemeKinds.ParseOrDefault(settings.Theme)),
        AutosaveEnabled = settings.AutosaveEnabled,
        SaveOnCloseAndLoadOnStart = settings.SaveOnCloseAndLoadOnStart,
        SkipStartupAnimation = settings.SkipStartupAnimation
    };

    private void RaiseChanged() => Changed?.Invoke();
}
