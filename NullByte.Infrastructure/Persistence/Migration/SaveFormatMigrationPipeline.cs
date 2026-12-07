using System.Text.Json.Nodes;

namespace NullByte.Infrastructure.Persistence.Migration;

/// <summary>
/// Advances a versioned save document to the current serialized format before it is
/// deserialized into the current DTO model. Historical DTO types are deliberately avoided.
/// </summary>
internal sealed class SaveFormatMigrationPipeline
{
    public const int CurrentVersion = 3;

    public JsonObject Migrate(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var version = ReadVersion(document);
        if (version > CurrentVersion)
            throw new SaveFormatException(
                $"Save format version {version} is newer than the supported version {CurrentVersion}.");

        if (version == 1)
        {
            MigrateV1ToV2(document);
            version = 2;
        }

        if (version == 2)
        {
            MigrateV2ToV3(document);
            version = 3;
        }

        if (version != CurrentVersion)
            throw new SaveFormatException(
                $"Save format version {version} is not supported. The current version is {CurrentVersion}.");

        return document;
    }

    private static void MigrateV1ToV2(JsonObject document)
    {
        if (document["payload"] is not JsonObject payload)
            throw new SaveFormatException("The save document is missing its payload.");

        // V1 did not persist content identity. Preserve that fact explicitly instead
        // of guessing which authored content set the save belongs to. Core rejects
        // this sentinel identity because compatibility cannot be established.
        payload["contentId"] = "legacy.unknown";
        payload["contentVersion"] = "unknown";
        document["formatVersion"] = 2;
    }

    private static void MigrateV2ToV3(JsonObject document)
    {
        if (document["payload"] is not JsonObject payload)
            throw new SaveFormatException("The save document is missing its payload.");

        // V2 stored one elapsed-time value. Treat it as completed simulation time;
        // there was no persisted accumulator or tick counter to recover.
        if (payload["elapsedGameTimeTicks"] is not JsonValue elapsedNode ||
            !elapsedNode.TryGetValue<long>(out var elapsedTicks) ||
            elapsedTicks < 0)
            throw new SaveFormatException("The save document contains invalid elapsed game time.");

        payload.Remove("elapsedGameTimeTicks");
        payload["simulationTimeTicks"] = elapsedTicks;
        payload["accumulatedTimeTicks"] = 0;
        payload["simulationTick"] = 0;
        document["formatVersion"] = 3;
    }

    private static int ReadVersion(JsonObject document)
    {
        if (!document.TryGetPropertyValue("formatVersion", out var versionNode) ||
            versionNode is not JsonValue versionValue ||
            !versionValue.TryGetValue<int>(out var version))
            throw new SaveFormatException("The save document is missing a valid 'formatVersion' value.");

        if (version < 1)
            throw new SaveFormatException($"Save format version {version} is invalid.");

        return version;
    }
}
