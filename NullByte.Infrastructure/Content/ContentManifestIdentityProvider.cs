using System.Text.Json;

namespace NullByte.Infrastructure.Content;

/// <summary>
/// Reads the authored content identity (<c>contentId</c> and <c>contentVersion</c>) from the
/// content manifest, so the version that saves are bound to is owned by the content itself.
/// A successfully read identity is cached; a missing or invalid manifest is retried on the next call.
/// </summary>
public sealed class ContentManifestIdentityProvider : IGameContentIdentityProvider
{
    private readonly string manifestPath;
    private readonly Lazy<GameContentIdentity> identity;

    public ContentManifestIdentityProvider()
        : this(Path.Combine(AppContext.BaseDirectory, "Content", "manifest.json"))
    {
    }

    public ContentManifestIdentityProvider(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);

        this.manifestPath = Path.GetFullPath(manifestPath);
        identity = new Lazy<GameContentIdentity>(Read, LazyThreadSafetyMode.PublicationOnly);
    }

    public GameContentIdentity Load() => identity.Value;

    private GameContentIdentity Read()
    {
        try
        {
            using var stream = File.OpenRead(manifestPath);
            using var document = JsonDocument.Parse(stream);

            if (document.RootElement.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("The content manifest must be a JSON object.");

            return new GameContentIdentity(
                ReadString(document.RootElement, "contentId"),
                ReadString(document.RootElement, "contentVersion"));
        }
        catch (Exception exception) when (exception is JsonException or ArgumentException)
        {
            throw new InvalidDataException(
                $"The content manifest '{manifestPath}' does not declare a valid content identity.",
                exception);
        }
    }

    private static string ReadString(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var property) ||
            property.ValueKind != JsonValueKind.String)
        {
            throw new ArgumentException($"The content manifest is missing the string property '{propertyName}'.");
        }

        return property.GetString()!;
    }
}
