using System.Text.Json.Nodes;

namespace NullByte.Core.Persistence.Migrations;

/// <summary>
/// Adds factions and augmentations to existing saves, empty. A player who has already installed a backdoor
/// is given the commands for them, because the first backdoor unlocks them from this version on.
/// </summary>
public sealed class V11ToV12Migration : ISaveMigration
{
    private const string FirstBackdoorMilestone = "tutorial.expansion.first-backdoor";
    private const string FirstBackdoorMessage = "system.first-backdoor";

    private static readonly string[] Capabilities =
    [
        "factions.inspect", "factions.manage", "augmentations.inspect", "augmentations.purchase", "prestige.install"
    ];

    public int FromVersion => 11;

    public void Migrate(JsonObject save)
    {
        ArgumentNullException.ThrowIfNull(save);

        save["factions"] = new JsonObject
        {
            ["invited"] = new JsonArray(),
            ["joined"] = new JsonArray(),
            ["reputation"] = new JsonArray(),
            ["favor"] = new JsonArray()
        };

        save["augmentations"] = new JsonObject
        {
            ["installed"] = new JsonArray(),
            ["queued"] = new JsonArray(),
            ["installCount"] = 0
        };

        var narrative = save["narrative"] as JsonObject
            ?? throw new InvalidDataException("The version 11 save has no narrative state.");

        var hasBackdoor = save["servers"] is JsonArray servers
            && servers.Any(server => server is JsonObject entry
                && entry["hasBackdoor"] is JsonValue value
                && value.TryGetValue<bool>(out var backdoor)
                && backdoor);

        if (!hasBackdoor)
            return;

        AddOnce(narrative, "completedMilestones", FirstBackdoorMilestone);
        AddOnce(narrative, "deliveredMessages", FirstBackdoorMessage);

        foreach (var capability in Capabilities)
            AddOnce(narrative, "unlockedCapabilities", capability);
    }

    private static void AddOnce(JsonObject narrative, string property, string value)
    {
        if (narrative[property] is not JsonArray array)
            return;

        if (!array.Any(item => item?.GetValue<string>() == value))
            array.Add(value);
    }
}
