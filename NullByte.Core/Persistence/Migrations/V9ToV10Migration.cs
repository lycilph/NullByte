using System.Text.Json.Nodes;

namespace NullByte.Core.Persistence.Migrations;

/// <summary>
/// Adds the SYSTEM dialogue state to existing saves, and opens the channel for a player who is already past
/// the first script (the channel is unlocked by that milestone from this version on).
/// </summary>
public sealed class V9ToV10Migration : ISaveMigration
{
    private const string FirstScriptMilestone = "tutorial.expansion.first-script";
    private const string DialogueCapability = "system.dialog";

    public int FromVersion => 9;

    public void Migrate(JsonObject save)
    {
        ArgumentNullException.ThrowIfNull(save);

        var narrative = save["narrative"] as JsonObject
            ?? throw new InvalidDataException("The version 9 save has no narrative state.");

        narrative["dialogue"] = new JsonObject
        {
            ["completed"] = new JsonArray(),
            ["choices"] = new JsonObject()
        };

        if (narrative["completedMilestones"] is JsonArray milestones
            && milestones.Any(milestone => milestone?.GetValue<string>() == FirstScriptMilestone)
            && narrative["unlockedCapabilities"] is JsonArray capabilities
            && !capabilities.Any(capability => capability?.GetValue<string>() == DialogueCapability))
        {
            capabilities.Add(DialogueCapability);
        }
    }
}
