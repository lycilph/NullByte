using System.Collections.Immutable;

namespace NullByte.Core.Content;

/// <summary>
/// Core-owned catalogue of narrative and rule condition types, their allowed contexts and fields.
/// </summary>
public static class ConditionCatalogue
{
    private static readonly ImmutableArray<ConditionContext> SharedContexts =
        [ConditionContext.Dialogue, ConditionContext.Rule];

    private static readonly ImmutableArray<ConditionContext> RuleContext =
        [ConditionContext.Rule];

    private static readonly ImmutableArray<ConditionTypeDefinition> DefinitionList =
    [
        new(
            "allOf",
            "All of",
            "Matches when every nested condition matches.",
            SharedContexts,
            [ConditionListField("conditions", "Conditions", "Conditions that must all match.")]),
        new(
            "anyOf",
            "Any of",
            "Matches when at least one nested condition matches.",
            SharedContexts,
            [ConditionListField("conditions", "Conditions", "Conditions of which at least one must match.")]),
        new(
            "not",
            "Not",
            "Negates a nested condition.",
            SharedContexts,
            [ConditionField("condition", "Condition", "Condition to negate.")]),
        new(
            "milestoneCompleted",
            "Milestone completed",
            "Matches when a milestone rule has completed in the current run.",
            SharedContexts,
            [ReferenceField("milestoneId", "Milestone", ContentReferenceKind.Milestone)]),
        new(
            "dialogueEntryCompleted",
            "Dialogue entry completed",
            "Matches when a dialogue entry has been completed.",
            SharedContexts,
            [ReferenceField("entryId", "Dialogue entry", ContentReferenceKind.DialogueEntry)]),
        new(
            "dialogueChoiceRecorded",
            "Dialogue choice recorded",
            "Matches when a dialogue entry's committed path contains a reply.",
            SharedContexts,
            [
                ReferenceField("entryId", "Dialogue entry", ContentReferenceKind.DialogueEntry),
                StringField("replyId", "Reply", "Reply ID within the dialogue entry.")
            ]),
        new(
            "discoveryRead",
            "Discovery read",
            "Matches when a discovery has been recorded.",
            SharedContexts,
            [ReferenceField("discoveryId", "Discovery", ContentReferenceKind.Discovery)]),
        new(
            "capabilityAvailable",
            "Capability available",
            "Matches when a gameplay unlock is effective or the run is Freeplay.",
            SharedContexts,
            [ReferenceField("capabilityId", "Capability", ContentReferenceKind.Unlock)]),
        new(
            "programOwned",
            "Program owned",
            "Matches when the player owns a program.",
            SharedContexts,
            [ReferenceField("programId", "Program", ContentReferenceKind.Program)]),
        new(
            "factionInvitationEligible",
            "Faction invitation eligible",
            "Matches when any faction currently meets its invitation requirements.",
            RuleContext,
            [])
    ];

    private static readonly ImmutableDictionary<string, ConditionTypeDefinition> ById =
        DefinitionList.ToImmutableDictionary(definition => definition.Id, StringComparer.Ordinal);

    public static ImmutableArray<ConditionTypeDefinition> Conditions => DefinitionList;

    public static ConditionTypeDefinition? Find(string? id) =>
        id is not null && ById.TryGetValue(id, out var definition) ? definition : null;

    public static bool TryGetDefinition(string? id, out ConditionTypeDefinition definition)
    {
        if (id is not null && ById.TryGetValue(id, out var found))
        {
            definition = found;
            return true;
        }

        definition = null!;
        return false;
    }

    public static string? GetIdentifier(NarrativeCondition? condition) => condition switch
    {
        AllOfCondition => "allOf",
        AnyOfCondition => "anyOf",
        NotCondition => "not",
        MilestoneCompletedCondition => "milestoneCompleted",
        DialogueEntryCompletedCondition => "dialogueEntryCompleted",
        DialogueChoiceRecordedCondition => "dialogueChoiceRecorded",
        DiscoveryReadCondition => "discoveryRead",
        CapabilityAvailableCondition => "capabilityAvailable",
        ProgramOwnedCondition => "programOwned",
        FactionInvitationEligibleCondition => "factionInvitationEligible",
        null => null,
        _ => null
    };

    public static bool TryGetDefinition(NarrativeCondition? condition, out ConditionTypeDefinition definition) =>
        TryGetDefinition(GetIdentifier(condition), out definition);

    public static bool IsAllowed(NarrativeCondition? condition, ConditionContext context) =>
        TryGetDefinition(condition, out var definition) && definition.Contexts.Contains(context);

    private static RuleFieldDefinition ConditionListField(
        string name,
        string displayName,
        string description) =>
        new(name, displayName, description, RuleFieldType.ConditionList, Required: true);

    private static RuleFieldDefinition ConditionField(
        string name,
        string displayName,
        string description) =>
        new(name, displayName, description, RuleFieldType.Condition, Required: true);

    private static RuleFieldDefinition StringField(
        string name,
        string displayName,
        string description) =>
        new(name, displayName, description, RuleFieldType.String, Required: true);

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
