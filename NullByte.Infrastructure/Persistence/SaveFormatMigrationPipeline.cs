using System.Text.Json.Nodes;

namespace NullByte.Infrastructure.Persistence;

/// <summary>
/// Advances a versioned save document to the current serialized format before it is
/// deserialized into the current DTO model. Historical DTO types are deliberately avoided.
/// </summary>
internal sealed class SaveFormatMigrationPipeline
{
    public const int CurrentVersion = 1;

    public JsonObject Migrate(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var version = ReadVersion(document);

        if (version > CurrentVersion)
        {
            throw new SaveFormatException(
                $"Save format version {version} is newer than the supported version {CurrentVersion}.");
        }

        // Version 1 is the first released format, so there are no historical migrations yet.
        // Add explicit version-to-version JsonObject transformations here as older formats
        // become supported. The serializer always consumes only the current DTO model.
        if (version != CurrentVersion)
        {
            throw new SaveFormatException(
                $"Save format version {version} is not supported. The current version is {CurrentVersion}.");
        }

        return document;
    }

    private static int ReadVersion(JsonObject document)
    {
        if (!document.TryGetPropertyValue("formatVersion", out var versionNode) ||
            versionNode is not JsonValue versionValue ||
            !versionValue.TryGetValue<int>(out var version))
        {
            throw new SaveFormatException("The save document is missing a valid 'formatVersion' value.");
        }

        if (version < 1)
            throw new SaveFormatException($"Save format version {version} is invalid.");

        return version;
    }
}
