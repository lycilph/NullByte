using NullByte.Core.Gameplay.EventRules;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

/// <summary>
/// Core-owned catalogue of supported event-rule effect types and their authoring metadata.
/// </summary>
public static class EffectCatalogue
{
    private static readonly ImmutableArray<EffectTypeDefinition> DefinitionList =
    [
        new(
            "grantUnlock",
            "Grant unlock",
            "Grants a gameplay unlock using the rule's lifetime.",
            [ReferenceField("unlockId", "Unlock", ContentReferenceKind.Unlock)]),
        new(
            "logEntry",
            "Log narrative entry",
            "Adds a narrative journal entry rendered with the triggering event.",
            [ReferenceField("entryId", "Narrative entry", ContentReferenceKind.NarrativeEntry)]),
        new(
            "recordDiscovery",
            "Record discovery",
            "Records a discovery permanently and logs its message the first time.",
            [ReferenceField("discoveryId", "Discovery", ContentReferenceKind.Discovery)]),
        new(
            "queueDialogueScene",
            "Queue dialogue scene",
            "Queues a dialogue scene if it is not already pending or completed.",
            [ReferenceField("entryId", "Dialogue entry", ContentReferenceKind.DialogueEntry)]),
        new(
            "evaluateFactionInvitations",
            "Evaluate faction invitations",
            "Invites every faction that currently meets its requirements.",
            [])
    ];

    private static readonly ImmutableDictionary<string, EffectTypeDefinition> ById =
        DefinitionList.ToImmutableDictionary(definition => definition.Id, StringComparer.Ordinal);

    public static ImmutableArray<EffectTypeDefinition> Effects => DefinitionList;

    public static EffectTypeDefinition? Find(string? id) =>
        id is not null && ById.TryGetValue(id, out var definition) ? definition : null;

    public static bool TryGetDefinition(string? id, out EffectTypeDefinition definition)
    {
        if (id is not null && ById.TryGetValue(id, out var found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    public static string? GetIdentifier(RuleEffect? effect) => effect switch
    {
        GrantUnlockEffect => "grantUnlock",
        LogEntryEffect => "logEntry",
        RecordDiscoveryEffect => "recordDiscovery",
        QueueDialogueSceneEffect => "queueDialogueScene",
        EvaluateFactionInvitationsEffect => "evaluateFactionInvitations",
        null => null,
        _ => null
    };

    public static bool TryGetDefinition(RuleEffect? effect, out EffectTypeDefinition definition) =>
        TryGetDefinition(GetIdentifier(effect), out definition);

    private static RuleFieldDefinition ReferenceField(
        string name,
        string displayName,
        ContentReferenceKind referenceKind) =>
        new(
            name,
            displayName,
            $"Reference to a {displayName.ToLowerInvariant()} definition.",
            RuleFieldType.ContentReference,
            Required: true,
            referenceKind);
}
