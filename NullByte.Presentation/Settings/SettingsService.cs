using System.IO;
using System.Text.Json;

namespace NullByte.Presentation.Settings;

/// <summary>
/// Presentation-only settings adapter stored separately from gameplay save snapshots.
/// Writes are atomic and missing/unreadable/invalid files safely default to classic.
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

    public SettingsService()
        : this(DefaultFilePath)
    {
    }

    public SettingsService(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        this.filePath = filePath;
    }

    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NullByte",
        FileName);

    public PresentationSettings Load()
    {
        lock (gate)
            return LoadCore();
    }

    public void Save(PresentationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        lock (gate)
            WriteCore(Normalize(settings));
    }

    public PresentationSettings Update(Func<PresentationSettings, PresentationSettings> update)
    {
        ArgumentNullException.ThrowIfNull(update);

        lock (gate)
        {
            var updated = update(LoadCore());
            var normalized = Normalize(updated);
            WriteCore(normalized);
            return normalized;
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
        AutosaveEnabled = settings.AutosaveEnabled,
        SaveOnCloseAndLoadOnStart = settings.SaveOnCloseAndLoadOnStart
    };
}
