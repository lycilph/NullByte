using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NullByte.Content.Narrative;
using NullByte.Content.Network;
using NullByte.Content.Progression;
using NullByte.Infrastructure.Content;
using NullByte.Core.Gameplay;

namespace NullByte.Infrastructure.ContentEditing;

/// <summary>
/// Loads typed authored definitions for the Content Editor and publishes individual files atomically.
/// </summary>
public sealed class ContentEditorStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly JsonSerializerOptions PublishJsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly string contentRoot;
    private readonly string manifestPath;
    private readonly ContentManifestProvider manifest;

    public ContentEditorStore(string contentRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRoot);
        this.contentRoot = Path.GetFullPath(contentRoot);
        manifestPath = Path.Combine(this.contentRoot, "manifest.json");
        manifest = new ContentManifestProvider(manifestPath);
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

    /// <summary>Returns the authoritative code-owned gameplay fact ids and payload fields.</summary>
    public static IReadOnlyList<ContentFactVocabularyEntry> GetFactVocabulary()
    {
        var vocabulary = new GameFactVocabulary();
        return GameFactVocabulary.KnownFactIds
            .Select(id => new ContentFactVocabularyEntry(id, vocabulary.GetPayloadFields(id)))
            .ToArray();
    }

    /// <summary>Runs progression validation, including the code-owned fact and payload-field vocabulary.</summary>
    public static IReadOnlyList<ProgressionContentValidationError> ValidateProgression(
        ProgressionContentDefinition progression,
        NarrativeEventContentDefinition? narrativeEvents = null)
    {
        ArgumentNullException.ThrowIfNull(progression);
        var errors = new ProgressionContentValidator().Validate(progression).ToList();
        var vocabulary = new GameFactVocabulary();
        foreach (var (milestone, index) in (progression.Milestones ?? []).Select((item, index) => (item, index)))
        {
            if (milestone is null || string.IsNullOrWhiteSpace(milestone.FactId))
                continue;
            if (!vocabulary.IsKnown(milestone.FactId))
            {
                errors.Add(new ProgressionContentValidationError(
                    "progression.fact.unknown",
                    $"milestones[{index}].factId",
                    $"Gameplay fact '{milestone.FactId}' is not registered in the code-owned fact vocabulary."));
                continue;
            }

            errors.AddRange(FactPayloadFilterValidator.Validate(
                milestone.FactId,
                milestone.Filters,
                $"milestones[{index}].filters",
                vocabulary,
                "progression.fact").Select(error =>
                    new ProgressionContentValidationError(error.Code, error.Path, error.Message)));

            if (!string.IsNullOrWhiteSpace(milestone.NarrativeEventId)
                && narrativeEvents is not null
                && !(narrativeEvents.Events ?? []).Any(item =>
                    item?.Id.Equals(milestone.NarrativeEventId, StringComparison.Ordinal) == true))
            {
                errors.Add(new ProgressionContentValidationError(
                    "progression.milestone.narrativeEvent.unknown",
                    $"milestones[{index}].narrativeEventId",
                    $"Narrative event '{milestone.NarrativeEventId}' does not exist."));
            }
        }

        return errors;
    }

    /// <summary>Runs the canonical network validator for the editor's current in-memory definition.</summary>
    public static IReadOnlyList<NetworkContentValidationError> ValidateNetwork(NetworkContentDefinition network)
    {
        ArgumentNullException.ThrowIfNull(network);
        return new NetworkContentValidator().Validate(network);
    }

    /// <summary>Checks whether the package identity or any manifest-declared source path changed.</summary>
    public bool HasManifestChanged(ContentEditorLoadResult baseline)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        try
        {
            var currentManifest = new ContentManifestProvider(manifestPath);
            var identity = currentManifest.Load();
            if (!string.Equals(identity.Id, baseline.Root.ContentId, StringComparison.Ordinal) ||
                !string.Equals(identity.Version, baseline.Root.ContentVersion, StringComparison.Ordinal))
                return true;

            foreach (var file in baseline.Files)
            {
                if (!string.Equals(
                    Path.GetFullPath(currentManifest.GetContentFilePath(file.Key)),
                    Path.GetFullPath(file.Path),
                    OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return true;
        }
    }

    /// <summary>Returns the current SHA-256 fingerprint of a manifest-declared source file.</summary>
    public string GetSourceContentHash(string key)
    {
        var path = manifest.GetContentFilePath(key);
        return Hash(File.ReadAllBytes(path));
    }

    /// <summary>
    /// Serializes one manifest-declared definition and atomically replaces its source file.
    /// The expected hash is checked immediately before replacement to avoid overwriting external edits.
    /// </summary>
    public string PublishFile(string key, object definition, string expectedSourceContentHash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedSourceContentHash);

        var destinationPath = manifest.GetContentFilePath(key);
        var directory = Path.GetDirectoryName(destinationPath)
            ?? throw new InvalidOperationException($"Content file '{key}' has no parent directory.");
        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(directory, $".{Path.GetFileName(destinationPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            var json = JsonSerializer.Serialize(definition, definition.GetType(), PublishJsonOptions);
            var bytes = Encoding.UTF8.GetBytes(json);
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            string currentHash;
            try
            {
                currentHash = Hash(File.ReadAllBytes(destinationPath));
            }
            catch (IOException)
            {
                throw new ContentSourceConflictException(key, destinationPath);
            }

            if (!string.Equals(currentHash, expectedSourceContentHash, StringComparison.Ordinal))
                throw new ContentSourceConflictException(key, destinationPath);

            File.Move(temporaryPath, destinationPath, overwrite: true);
            return Hash(bytes);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

    private ContentFileSnapshot LoadFile<T>(string key) where T : class
    {
        string path = Path.Combine(contentRoot, key);
        try
        {
            path = manifest.GetContentFilePath(key);
            var bytes = File.ReadAllBytes(path);
            var json = Encoding.UTF8.GetString(bytes);
            var definition = JsonSerializer.Deserialize<T>(json, JsonOptions);
            return definition is null
                ? new ContentFileSnapshot(key, path, null, "The file contains an empty JSON value.", Hash(bytes))
                : new ContentFileSnapshot(key, path, definition, null, Hash(bytes));
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            return new ContentFileSnapshot(key, path, null, exception.Message);
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}

/// <summary>Raised when a source file no longer matches the version originally loaded by the editor.</summary>
public sealed class ContentSourceConflictException(string key, string path)
    : IOException($"Content file '{key}' changed outside the editor: {path}")
{
    public string FileKey { get; } = key;
    public string FilePath { get; } = path;
}
