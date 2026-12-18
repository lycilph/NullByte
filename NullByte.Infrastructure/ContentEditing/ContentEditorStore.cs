using System.Text.Json;
using NullByte.Content.Narrative;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.Infrastructure.Content;

namespace NullByte.Infrastructure.ContentEditing;

/// <summary>
/// Loads typed authored definitions for the Content Editor. This is the editor's file-system boundary;
/// it deliberately provides no write or publish operation in F1.2.
/// </summary>
public sealed class ContentEditorStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string contentRoot;
    private readonly ContentManifestProvider manifest;

    public ContentEditorStore(string contentRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        this.contentRoot = Path.GetFullPath(contentRoot);
        manifest = new ContentManifestProvider(Path.Combine(this.contentRoot, "manifest.json"));
    }

    public ContentEditorLoadResult Load()
    {
        var identity = manifest.Load();
        var root = new ContentEditorRoot(contentRoot, identity.Id, identity.Version);
        ContentFileSnapshot[] files =
        [
            LoadFile<NetworkContentDefinition>("network"),
            LoadFile<ProgressionContentDefinition>("progression"),
            LoadFile<NarrativeEventContentDefinition>("narrativeEvents"),
            LoadFile<DiscoveryContentDefinition>("discoveries"),
            LoadFile<DialogueContentDefinition>("dialogue"),
            LoadFile<ImageCatalogContentDefinition>("images")
        ];
        return new ContentEditorLoadResult(root, files);
    }

    /// <summary>Runs the canonical network validator for the editor's current in-memory definition.</summary>
    public static IReadOnlyList<NetworkContentValidationError> ValidateNetwork(NetworkContentDefinition network)
    {
        ArgumentNullException.ThrowIfNull(network);
        return new NetworkContentValidator().Validate(network);
    }

    private ContentFileSnapshot LoadFile<T>(string key) where T : class
    {
        string path = Path.Combine(contentRoot, key);
        try
        {
            path = manifest.GetContentFilePath(key);
            var json = File.ReadAllText(path);
            var definition = JsonSerializer.Deserialize<T>(json, JsonOptions);
            return definition is null
                ? new ContentFileSnapshot(key, path, null, "The file contains an empty JSON value.")
                : new ContentFileSnapshot(key, path, definition, null);
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            return new ContentFileSnapshot(key, path, null, exception.Message);
        }
    }
}
