using System.Text.Json.Nodes;

namespace NullByte.Infrastructure.Persistence.Migration;

/// <summary>Advances versioned save documents to the current serialized format.</summary>
internal sealed class SaveFormatMigrationPipeline
{
    public const int CurrentVersion = 12;

    public JsonObject Migrate(JsonObject document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var version = ReadVersion(document);
        if (version > CurrentVersion)
            throw new SaveFormatException($"Save format version {version} is newer than the supported version {CurrentVersion}.");
        if (version == 1) { MigrateV1ToV2(document); version = 2; }
        if (version == 2) { MigrateV2ToV3(document); version = 3; }
        if (version == 3) { MigrateV3ToV4(document); version = 4; }
        if (version == 4) { MigrateV4ToV5(document); version = 5; }
        if (version == 5) { MigrateV5ToV6(document); version = 6; }
        if (version == 6) { MigrateV6ToV7(document); version = 7; }
        if (version == 7) { MigrateV7ToV8(document); version = 8; }
        if (version == 8) { MigrateV8ToV9(document); version = 9; }
        if (version == 9) { MigrateV9ToV10(document); version = 10; }
        if (version == 10) { MigrateV10ToV11(document); version = 11; }
        if (version == 11) { MigrateV11ToV12(document); version = 12; }
        if (version != CurrentVersion)
            throw new SaveFormatException($"Save format version {version} is not supported. The current version is {CurrentVersion}.");
        return document;
    }

    private static void MigrateV1ToV2(JsonObject document)
    {
        var payload = GetPayload(document);
        payload["contentId"] = "legacy.unknown";
        payload["contentVersion"] = "unknown";
        document["formatVersion"] = 2;
    }

    private static void MigrateV2ToV3(JsonObject document)
    {
        var payload = GetPayload(document);
        if (payload["elapsedGameTimeTicks"] is not JsonValue elapsedNode ||
            !elapsedNode.TryGetValue<long>(out var elapsedTicks) || elapsedTicks < 0)
            throw new SaveFormatException("The save document contains invalid elapsed game time.");
        payload.Remove("elapsedGameTimeTicks");
        payload["simulationTimeTicks"] = elapsedTicks;
        payload["accumulatedTimeTicks"] = 0;
        payload["simulationTick"] = 0;
        document["formatVersion"] = 3;
    }

    private static void MigrateV3ToV4(JsonObject document)
    {
        var payload = GetPayload(document);
        payload["playerSkillExperience"] ??= new JsonObject();
        if (payload["servers"] is not JsonArray servers)
            throw new SaveFormatException("The save document does not contain a valid server collection.");
        foreach (var node in servers)
        {
            if (node is not JsonObject server)
                throw new SaveFormatException("The save document contains an invalid server entry.");
            server["baseDifficulty"] ??= 0;
            server["requiredHackingLevel"] ??= 1;
            server["growthParameter"] ??= 0;
            server["hasBackdoor"] ??= false;
        }
        document["formatVersion"] = 4;
    }

    private static void MigrateV4ToV5(JsonObject document)
    {
        var payload = GetPayload(document);
        payload["files"] ??= new JsonArray();
        payload["directories"] ??= new JsonArray();
        payload["playerWorkingDirectory"] ??= "";
        payload["discoveredServerIds"] ??= new JsonArray();
        document["formatVersion"] = 5;
    }

    private static void MigrateV5ToV6(JsonObject document)
    {
        var payload = GetPayload(document);
        payload["botnet"] ??= new JsonObject { ["totalEarned"] = 0, ["nodes"] = new JsonArray() };
        document["formatVersion"] = 6;
    }

    private static void MigrateV6ToV7(JsonObject document)
    {
        var payload = GetPayload(document);
        payload["companyReputation"] ??= new JsonObject();
        payload["employment"] ??= new JsonObject();
        document["formatVersion"] = 7;
    }

    private static void MigrateV7ToV8(JsonObject document)
    {
        var payload = GetPayload(document);
        payload["purchasedProgramIds"] ??= new JsonArray();
        if (payload["servers"] is not JsonArray servers)
            throw new SaveFormatException("The save document does not contain a valid server collection.");
        foreach (var node in servers)
        {
            if (node is not JsonObject server)
                throw new SaveFormatException("The save document contains an invalid server entry.");
            server["supportedPorts"] ??= new JsonArray();
            server["openedPorts"] ??= new JsonArray();
            server["requiredPorts"] ??= 0;
        }
        document["formatVersion"] = 8;
    }

    private static void MigrateV8ToV9(JsonObject document)
    {
        var payload = GetPayload(document);
        if (payload["servers"] is not JsonArray servers)
            throw new SaveFormatException("The save document does not contain a valid server collection.");
        foreach (var node in servers)
        {
            if (node is not JsonObject server)
                throw new SaveFormatException("The save document contains an invalid server entry.");
            server["isCloudServer"] ??= false;
        }
        document["formatVersion"] = 9;
    }

    private static void MigrateV9ToV10(JsonObject document)
    {
        var payload = GetPayload(document);
        // Saves predating M8 have no tutorial history. Preserve their unrestricted gameplay.
        payload["progressionMode"] ??= "Freeplay";
        payload["completedMilestoneIds"] ??= new JsonArray();
        document["formatVersion"] = 10;
    }

    private static void MigrateV10ToV11(JsonObject document)
    {
        var payload = GetPayload(document);
        // Dialogue history and delivery persistence were introduced in v11. Preserve any
        // fields already present, but default older v10 saves to empty durable collections.
        payload["completedDialogueEntryIds"] ??= new JsonArray();
        payload["committedDialogueChoices"] ??= new JsonArray();
        payload["pendingDialogueSceneIds"] ??= new JsonArray();
        payload["pendingNarrativeDeliveries"] ??= new JsonArray();
        payload["acknowledgedNarrativeDeliveryIds"] ??= new JsonArray();
        document["formatVersion"] = 11;
    }

    private static void MigrateV11ToV12(JsonObject document)
    {
        var payload = GetPayload(document);
        if (payload["servers"] is not JsonArray servers)
            throw new SaveFormatException("The save document does not contain a valid server collection.");

        var hasBackdoor = false;
        foreach (var node in servers)
        {
            if (node is not JsonObject server ||
                server["hasBackdoor"] is not JsonValue backdoorNode ||
                !backdoorNode.TryGetValue<bool>(out var serverHasBackdoor))
            {
                throw new SaveFormatException("The save document contains an invalid server entry.");
            }

            hasBackdoor |= serverHasBackdoor;
        }

        // A backdoor predating narrative progression already represents the first-backdoor
        // milestone. Do not grant Tutorial milestones to established Freeplay saves.
        if (string.Equals(payload["progressionMode"]?.GetValue<string>(), "Tutorial", StringComparison.Ordinal) &&
            hasBackdoor)
        {
            if (payload["completedMilestoneIds"] is not JsonArray milestones)
                throw new SaveFormatException("The save document does not contain a valid progression milestone collection.");

            const string firstBackdoorMilestone = "tutorial.expansion.first-backdoor";
            if (!milestones.Any(node => string.Equals(node?.GetValue<string>(), firstBackdoorMilestone, StringComparison.Ordinal)))
                milestones.Add(firstBackdoorMilestone);
        }

        document["formatVersion"] = 12;
    }

    private static JsonObject GetPayload(JsonObject document)
        => document["payload"] as JsonObject
            ?? throw new SaveFormatException("The save document is missing its payload.");

    private static int ReadVersion(JsonObject document)
    {
        if (!document.TryGetPropertyValue("formatVersion", out var versionNode) ||
            versionNode is not JsonValue versionValue ||
            !versionValue.TryGetValue<int>(out var version))
            throw new SaveFormatException("The save document is missing a valid 'formatVersion' value.");
        if (version < 1) throw new SaveFormatException($"Save format version {version} is invalid.");
        return version;
    }
}
