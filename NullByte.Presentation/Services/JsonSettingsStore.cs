using System.IO;
using System.Text.Json;

namespace NullByte.Presentation.Services;

public sealed class JsonSettingsStore : ISettingsStore
{
    private static readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = true };

    private readonly string filePath;

    public JsonSettingsStore() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NullByte", "settings.json")) { }

    public JsonSettingsStore(string filePath)
    {
        this.filePath = filePath;
    }

    public AppSettings Load()
    {
        if (!File.Exists(filePath))
            return new AppSettings();

        try
        {
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath), jsonOptions)
                ?? new AppSettings();
        }
        catch (JsonException)
        {
            return new AppSettings();
        }
        catch (IOException)
        {
            return new AppSettings();
        }
    }

    public void Save(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        var json = JsonSerializer.Serialize(settings, jsonOptions);
        File.WriteAllText(filePath, json);
    }
}