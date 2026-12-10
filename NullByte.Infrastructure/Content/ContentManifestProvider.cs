using System.Text.Json;
using NullByte.Core.Persistence.Contracts;
using NullByte.Core.Persistence.Model;

namespace NullByte.Infrastructure.Content;

/// <summary>
/// Reads the authored content manifest, providing both its identity and paths to declared content files.
/// A successfully read manifest is cached; a missing or invalid manifest is retried on the next call.
/// </summary>
public sealed class ContentManifestProvider : IGameContentIdentityProvider
{
    private readonly string manifestPath;
    private readonly Lazy<ManifestData> manifest;

    public ContentManifestProvider()
        : this(Path.Combine(AppContext.BaseDirectory, "Content", "manifest.json"))
    {
    }

    public ContentManifestProvider(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);

        this.manifestPath = Path.GetFullPath(manifestPath);
        manifest = new Lazy<ManifestData>(Read, LazyThreadSafetyMode.PublicationOnly);
    }

    /// <summary>Returns the identity of the active authored content.</summary>
    public GameContentIdentity Load() => manifest.Value.Identity;

    /// <summary>Resolves a manifest entry to a path contained within the manifest directory.</summary>
    public string GetContentFilePath(string contentName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentName);

        var files = manifest.Value.Files;
        if (!files.TryGetValue(contentName, out var relativePath) || string.IsNullOrWhiteSpace(relativePath))
        {
            throw new InvalidDataException(
                $"The content manifest '{manifestPath}' must declare a non-empty '{contentName}' file.");
        }

        if (Path.IsPathRooted(relativePath))
        {
            throw new InvalidDataException(
                $"The '{contentName}' manifest entry must be a relative path.");
        }

        try
        {
            var contentDirectory = Path.GetDirectoryName(manifestPath)!;
            var contentPath = Path.GetFullPath(Path.Combine(contentDirectory, relativePath));
            var relativeToContent = Path.GetRelativePath(contentDirectory, contentPath);
            if (Path.IsPathRooted(relativeToContent) ||
                relativeToContent == "." ||
                relativeToContent == ".." ||
                relativeToContent.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ||
                relativeToContent.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    $"The '{contentName}' manifest entry must resolve within the content directory.");
            }

            return contentPath;
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException(
                $"The '{contentName}' manifest entry is not a valid relative path.",
                exception);
        }
    }

    private ManifestData Read()
    {
        try
        {
            using var stream = File.OpenRead(manifestPath);
            using var document = JsonDocument.Parse(stream);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("The content manifest must be a JSON object.");

            var identity = new GameContentIdentity(
                ReadString(document.RootElement, "contentId"),
                ReadString(document.RootElement, "contentVersion"));

            var files = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                    files[property.Name] = property.Value.GetString()!;
            }

            return new ManifestData(identity, files);
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new InvalidDataException(
                $"The content manifest '{manifestPath}' is invalid.",
                exception);
        }
    }

    private static string ReadString(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(property.GetString()))
        {
            throw new ArgumentException(
                $"The content manifest is missing a non-empty string property '{propertyName}'.");
        }

        return property.GetString()!;
    }

    private sealed record ManifestData(
        GameContentIdentity Identity,
        IReadOnlyDictionary<string, string> Files);
}
