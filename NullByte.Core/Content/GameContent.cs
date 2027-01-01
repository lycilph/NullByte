using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record GameContent
{
    public const string InitializationEntryId = "system.initialization";
    public const string HardwareAdvertEntryId = "entries.hardware-advert";
    public const string HardwarePurchasedEntryId = "entries.hardware-purchased";

    public const string HardwareAdvertHostname = "n00dles";
    public const string HardwareAdvertPath = "advert/new-cyberdeck.msg";

    public const string TestLabFactionId = "test-lab";
    public const string GhostlineFactionId = "ghostline";
    public const string NightwatchFactionId = "nightwatch";
    public const string RedlineFactionId = "redline";
    public const string BlackiceCircleFactionId = "blackice-circle";
    public const string NullOrderFactionId = "null-order";

    public const string TestAugmentationId = "test-augmentation";
    public const string NeurofluxGovernorAugmentationId = "neuroflux-governor";

    public const string KestrelIxHardwareId = "kestrel-ix";

    public const string OmnitechCompanyId = "omnitech";
    public const string MugCrimeId = "mug";
    public const string BruteSshProgramId = "brutessh";

    public ImmutableArray<NarrativeEntryDefinition> NarrativeEntries { get; init; } = [];

    public ImmutableArray<DiscoveryDefinition> Discoveries { get; init; } = [];

    public ImmutableArray<DialogueEntryDefinition> Dialogues { get; init; } = [];

    public ImmutableArray<UnlockDefinition> Unlocks { get; init; } = [];

    public ImmutableArray<JournalGuideEntryDefinition> JournalGuideEntries { get; init; } = [];

    public ImmutableArray<FacilityDefinition> Facilities { get; init; } = [];

    public ImmutableArray<CourseDefinition> Courses { get; init; } = [];

    public ImmutableArray<CompanyDefinition> Companies { get; init; } = [];

    public ImmutableArray<CrimeDefinition> Crimes { get; init; } = [];

    public ImmutableArray<FactionDefinition> Factions { get; init; } = [];

    public ImmutableArray<AugmentationDefinition> Augmentations { get; init; } = [];

    public ImmutableArray<HardwareDefinition> Hardware { get; init; } = [];

    public ImmutableArray<ProgramDefinition> Programs { get; init; } = [];

    public ImmutableArray<EventRuleDefinition> Rules { get; init; } = [];

    public ImmutableArray<string> MilestoneIds =>
        Rules.IsDefaultOrEmpty
            ? []
            : [.. Rules.Where(rule => rule is not null && rule.Milestone).Select(rule => rule.Id)];

    public NarrativeEntryDefinition? FindNarrativeEntry(string id) =>
        NarrativeEntries.FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal));

    public DiscoveryDefinition? FindDiscovery(string id) =>
        FindTrimmed(Discoveries, id, discovery => discovery.Id);

    public DiscoveryDefinition? FindDiscoveryForFile(string hostname, string path)
    {
        if (string.IsNullOrWhiteSpace(hostname) || string.IsNullOrWhiteSpace(path))
            return null;
        var normalizedHost = hostname.Trim();
        var normalizedPath = path.Trim().Trim('/');
        return Discoveries.FirstOrDefault(discovery =>
            discovery is not null &&
            string.Equals(discovery.Hostname, normalizedHost, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(discovery.Path.Trim('/'), normalizedPath, StringComparison.OrdinalIgnoreCase));
    }

    public DialogueEntryDefinition? FindDialogueEntry(string id) =>
        FindTrimmed(Dialogues, id, entry => entry.Id);

    public UnlockDefinition? FindUnlock(string id) =>
        FindTrimmed(Unlocks, id, unlock => unlock.Id);

    public FacilityDefinition? FindFacility(string id) =>
        FindTrimmed(Facilities, id, facility => facility.Id);

    public CourseDefinition? FindCourse(string id) =>
        FindTrimmed(Courses, id, course => course.Id);

    public CompanyDefinition? FindCompany(string id) =>
        FindTrimmed(Companies, id, company => company.Id);

    public CrimeDefinition? FindCrime(string id) =>
        FindTrimmed(Crimes, id, crime => crime.Id);

    public FactionDefinition? FindFaction(string id) =>
        FindTrimmed(Factions, id, faction => faction.Id);

    public AugmentationDefinition? FindAugmentation(string id) =>
        FindTrimmed(Augmentations, id, augmentation => augmentation.Id);

    public HardwareDefinition? FindHardware(string id) =>
        FindTrimmed(Hardware, id, hardware => hardware.Id);

    public ProgramDefinition? FindProgram(string id) =>
        FindTrimmed(Programs, id, program => program.Id);

    public EventRuleDefinition? FindRule(string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || Rules.IsDefaultOrEmpty)
            return null;
        return Rules.FirstOrDefault(rule =>
            rule is not null &&
            string.Equals(rule.Id, id, StringComparison.Ordinal));
    }

    private static T? FindTrimmed<T>(ImmutableArray<T> items, string? id, Func<T, string> idSelector)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        var trimmed = id.Trim();
        return items.FirstOrDefault(item =>
            item is not null &&
            string.Equals(idSelector(item), trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public void Validate() => Validate(null);

    public void Validate(IReadOnlyCollection<string>? knownServerHostnames)
    {
        var entryIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in NarrativeEntries)
        {
            if (entry is null)
                throw new ArgumentException("Narrative entries cannot contain null values.", nameof(NarrativeEntries));
            if (string.IsNullOrWhiteSpace(entry.Id))
                throw new ArgumentException("Narrative entry IDs must be non-empty.", nameof(NarrativeEntries));
            if (!entryIds.Add(entry.Id))
                throw new ArgumentException($"Duplicate narrative entry ID '{entry.Id}'.", nameof(NarrativeEntries));
            if (entry.TextTemplate is null)
                throw new ArgumentException($"Narrative entry '{entry.Id}' requires a text template.", nameof(NarrativeEntries));
        }

        ValidateNarrativeDiscoveryAndDialogueContent(knownServerHostnames);
        ValidateFacilitiesAndCourses();
        var companyIds = ValidateCompaniesAndCollectIds();
        ValidateCrimes();
        ValidateFactionContent(companyIds, knownServerHostnames);
        ValidateCompanyRankRequirements(companyIds);
        ValidateAugmentationContent();
        ValidateHardwareContent();
        ValidateProgramContent();
        ValidateUnlockAndGuideContent();
        ValidateRules();
        ValidateNarrativeConditions();
    }

    private void ValidateNarrativeDiscoveryAndDialogueContent(IReadOnlyCollection<string>? knownServerHostnames)
    {
        if (Discoveries.IsDefault)
            throw new ArgumentException("Discoveries cannot be default.", nameof(Discoveries));
        if (Dialogues.IsDefault)
            throw new ArgumentException("Dialogues cannot be default.", nameof(Dialogues));

        var knownHostnames = knownServerHostnames?
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var discoveryIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var discovery in Discoveries)
        {
            if (discovery is null)
                throw new ArgumentException("Discoveries cannot contain null values.", nameof(Discoveries));
            if (string.IsNullOrWhiteSpace(discovery.Id) || discovery.Id != discovery.Id.Trim())
                throw new ArgumentException("Discovery IDs must be non-empty and trimmed.", nameof(Discoveries));
            if (!discoveryIds.Add(discovery.Id))
                throw new ArgumentException($"Duplicate discovery ID '{discovery.Id}'.", nameof(Discoveries));
            if (discovery.TextTemplate is null)
                throw new ArgumentException($"Discovery '{discovery.Id}' requires a text template.", nameof(Discoveries));
            if (string.IsNullOrWhiteSpace(discovery.Hostname) || discovery.Hostname != discovery.Hostname.Trim())
                throw new ArgumentException($"Discovery '{discovery.Id}' requires a hostname.", nameof(Discoveries));
            if (knownHostnames is not null && !knownHostnames.Contains(discovery.Hostname))
                throw new ArgumentException($"Discovery '{discovery.Id}' references unknown server '{discovery.Hostname}'.", nameof(Discoveries));
            if (string.IsNullOrWhiteSpace(discovery.Path) || discovery.Path != discovery.Path.Trim())
                throw new ArgumentException($"Discovery '{discovery.Id}' requires a path.", nameof(Discoveries));
            if (discovery.Classification is not null &&
                discovery.Classification is not ("optional" or "required"))
            {
                throw new ArgumentException(
                    $"Discovery '{discovery.Id}' has unknown classification '{discovery.Classification}'.",
                    nameof(Discoveries));
            }
        }

        var dialogueIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var discoveryKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var discovery in Discoveries)
        {
            if (!discoveryKeys.Add($"{discovery.Hostname}|{discovery.Path}"))
                throw new ArgumentException(
                    $"Duplicate discovery for '{discovery.Hostname}:{discovery.Path}'.",
                    nameof(Discoveries));
        }

        foreach (var entry in Dialogues)
        {
            if (entry is null)
                throw new ArgumentException("Dialogues cannot contain null values.", nameof(Dialogues));
            if (string.IsNullOrWhiteSpace(entry.Id) || entry.Id != entry.Id.Trim())
                throw new ArgumentException("Dialogue entry IDs must be non-empty and trimmed.", nameof(Dialogues));
            if (!dialogueIds.Add(entry.Id))
                throw new ArgumentException($"Duplicate dialogue entry ID '{entry.Id}'.", nameof(Dialogues));
            if (!Enum.IsDefined(entry.Kind))
                throw new ArgumentException($"Dialogue entry '{entry.Id}' has an unknown kind.", nameof(Dialogues));
            if (string.IsNullOrWhiteSpace(entry.Act))
                throw new ArgumentException($"Dialogue entry '{entry.Id}' requires an act.", nameof(Dialogues));
            if (string.IsNullOrWhiteSpace(entry.Category))
                throw new ArgumentException($"Dialogue entry '{entry.Id}' requires a category.", nameof(Dialogues));
            if (string.IsNullOrWhiteSpace(entry.Title))
                throw new ArgumentException($"Dialogue entry '{entry.Id}' requires a title.", nameof(Dialogues));
            if (string.IsNullOrWhiteSpace(entry.RootNodeId) || entry.RootNodeId != entry.RootNodeId.Trim())
                throw new ArgumentException($"Dialogue entry '{entry.Id}' requires a root node ID.", nameof(Dialogues));
            if (entry.Nodes.IsDefaultOrEmpty)
                throw new ArgumentException($"Dialogue entry '{entry.Id}' requires at least one node.", nameof(Dialogues));

            if (entry.Kind == DialogueEntryKind.Scene)
            {
                if (string.IsNullOrWhiteSpace(entry.PendingNotice))
                    throw new ArgumentException($"Dialogue scene '{entry.Id}' requires a pending notice.", nameof(Dialogues));
            }
            else if (entry.PendingNotice is not null)
            {
                throw new ArgumentException($"Dialogue topic '{entry.Id}' cannot define a pending notice.", nameof(Dialogues));
            }

            if (entry.Requirements is not null)
                ValidateConditionShape(
                    entry.Requirements,
                    $"Dialogue entry '{entry.Id}' requirements",
                    ConditionContext.Dialogue);

            var nodeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var repliesByNode = new List<(string NodeId, ImmutableArray<DialogueReplyDefinition> Replies)>();
            var additionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var node in entry.Nodes)
            {
                if (node is null)
                    throw new ArgumentException($"Dialogue entry '{entry.Id}' contains a null node.", nameof(Dialogues));
                if (string.IsNullOrWhiteSpace(node.Id) || node.Id != node.Id.Trim())
                    throw new ArgumentException($"Dialogue entry '{entry.Id}' node IDs must be non-empty and trimmed.", nameof(Dialogues));
                if (!nodeIds.Add(node.Id))
                    throw new ArgumentException($"Dialogue entry '{entry.Id}' contains duplicate node ID '{node.Id}'.", nameof(Dialogues));
                if (node.Text is null)
                    throw new ArgumentException($"Dialogue entry '{entry.Id}' node '{node.Id}' requires text.", nameof(Dialogues));
                if (node.Replies.IsDefault)
                    throw new ArgumentException($"Dialogue entry '{entry.Id}' node '{node.Id}' requires a replies collection.", nameof(Dialogues));
                if (!node.Additions.IsDefault)
                {
                    foreach (var addition in node.Additions)
                    {
                        if (addition is null)
                            throw new ArgumentException($"Dialogue entry '{entry.Id}' node '{node.Id}' contains a null addition.", nameof(Dialogues));
                        if (string.IsNullOrWhiteSpace(addition.Id) || addition.Id != addition.Id.Trim())
                            throw new ArgumentException($"Dialogue entry '{entry.Id}' node '{node.Id}' addition IDs must be non-empty and trimmed.", nameof(Dialogues));
                        if (!additionIds.Add(addition.Id))
                            throw new ArgumentException($"Dialogue entry '{entry.Id}' contains duplicate addition ID '{addition.Id}'.", nameof(Dialogues));
                        if (string.IsNullOrWhiteSpace(addition.Text))
                            throw new ArgumentException($"Dialogue entry '{entry.Id}' node '{node.Id}' addition '{addition.Id}' requires text.", nameof(Dialogues));
                        if (addition.Condition is null)
                            throw new ArgumentException($"Dialogue entry '{entry.Id}' node '{node.Id}' addition '{addition.Id}' requires a condition.", nameof(Dialogues));
                        ValidateConditionShape(
                            addition.Condition,
                            $"Dialogue entry '{entry.Id}' addition '{addition.Id}'",
                            ConditionContext.Dialogue);
                    }
                }
                repliesByNode.Add((node.Id, node.Replies));
            }

            if (!nodeIds.Contains(entry.RootNodeId))
                throw new ArgumentException($"Dialogue entry '{entry.Id}' references missing root node '{entry.RootNodeId}'.", nameof(Dialogues));

            var allReplyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (nodeId, replies) in repliesByNode)
            {
                var replyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var reply in replies)
                {
                    if (reply is null)
                        throw new ArgumentException($"Dialogue node '{nodeId}' contains a null reply.", nameof(Dialogues));
                    if (string.IsNullOrWhiteSpace(reply.Id) || reply.Id != reply.Id.Trim())
                        throw new ArgumentException($"Dialogue node '{nodeId}' reply IDs must be non-empty and trimmed.", nameof(Dialogues));
                    if (!replyIds.Add(reply.Id))
                        throw new ArgumentException($"Dialogue node '{nodeId}' contains duplicate reply ID '{reply.Id}'.", nameof(Dialogues));
                    if (!allReplyIds.Add(reply.Id))
                        throw new ArgumentException($"Dialogue entry '{entry.Id}' contains duplicate reply ID '{reply.Id}'.", nameof(Dialogues));
                    if (string.IsNullOrWhiteSpace(reply.Text))
                        throw new ArgumentException($"Dialogue node '{nodeId}' reply '{reply.Id}' requires text.", nameof(Dialogues));
                    if (reply.NextNodeId is not null)
                    {
                        if (string.IsNullOrWhiteSpace(reply.NextNodeId) || reply.NextNodeId != reply.NextNodeId.Trim())
                            throw new ArgumentException($"Dialogue node '{nodeId}' reply '{reply.Id}' has an invalid next node ID.", nameof(Dialogues));
                        if (!nodeIds.Contains(reply.NextNodeId))
                        {
                            throw new ArgumentException(
                                $"Dialogue node '{nodeId}' reply '{reply.Id}' references unknown node '{reply.NextNodeId}'.",
                                nameof(Dialogues));
                        }
                    }
                }
            }
        }
    }

    private static void ValidateConditionShape(
        NarrativeCondition condition,
        string owner,
        ConditionContext context)
    {
        var conditionId = ConditionCatalogue.GetIdentifier(condition);
        if (conditionId is null)
            throw new ArgumentException($"{owner} uses an unknown condition type.", nameof(Dialogues));
        if (!ConditionCatalogue.IsAllowed(condition, context))
        {
            throw new ArgumentException(
                $"{owner} uses condition '{conditionId}', which is not allowed in {context} context.",
                nameof(Dialogues));
        }

        switch (condition)
        {
            case AllOfCondition allOf:
                ValidateConditionList(allOf.Conditions, owner, context);
                break;
            case AnyOfCondition anyOf:
                ValidateConditionList(anyOf.Conditions, owner, context);
                break;
            case NotCondition not:
                if (not.Condition is null)
                    throw new ArgumentException($"{owner} has a null inner condition.", nameof(Dialogues));
                ValidateConditionShape(not.Condition, owner, context);
                break;
            case MilestoneCompletedCondition milestone:
                RequireConditionId(milestone.MilestoneId, owner, "milestone");
                break;
            case DialogueEntryCompletedCondition completed:
                RequireConditionId(completed.EntryId, owner, "entry");
                break;
            case DialogueChoiceRecordedCondition choice:
                RequireConditionId(choice.EntryId, owner, "entry");
                RequireConditionId(choice.ReplyId, owner, "reply");
                break;
            case DiscoveryReadCondition discovery:
                RequireConditionId(discovery.DiscoveryId, owner, "discovery");
                break;
            case CapabilityAvailableCondition capability:
                RequireConditionId(capability.CapabilityId, owner, "capability");
                break;
            case ProgramOwnedCondition program:
                RequireConditionId(program.ProgramId, owner, "program");
                break;
            case FactionInvitationEligibleCondition:
                break;
            default:
                throw new ArgumentException($"{owner} uses an unknown condition type.", nameof(Dialogues));
        }
    }

    private static void ValidateConditionList(
        ImmutableArray<NarrativeCondition> conditions,
        string owner,
        ConditionContext context)
    {
        if (conditions.IsDefaultOrEmpty)
            throw new ArgumentException($"{owner} requires at least one condition.", nameof(Dialogues));
        foreach (var child in conditions)
        {
            if (child is null)
                throw new ArgumentException($"{owner} contains a null condition.", nameof(Dialogues));
            ValidateConditionShape(child, owner, context);
        }
    }

    private static void RequireConditionId(string? value, string owner, string kind)
    {
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
            throw new ArgumentException($"{owner} requires a non-empty trimmed {kind} ID.", nameof(Dialogues));
    }

    private void ValidateUnlockAndGuideContent()
    {
        if (Unlocks.IsDefault)
            throw new ArgumentException("Unlocks cannot be default.", nameof(Unlocks));
        if (JournalGuideEntries.IsDefault)
            throw new ArgumentException("Journal guide entries cannot be default.", nameof(JournalGuideEntries));

        var unlockIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var unlock in Unlocks)
        {
            if (unlock is null)
                throw new ArgumentException("Unlocks cannot contain null values.", nameof(Unlocks));
            if (string.IsNullOrWhiteSpace(unlock.Id) || unlock.Id != unlock.Id.Trim())
                throw new ArgumentException("Unlock IDs must be non-empty and trimmed.", nameof(Unlocks));
            if (!unlockIds.Add(unlock.Id))
                throw new ArgumentException($"Duplicate unlock ID '{unlock.Id}'.", nameof(Unlocks));
            if (string.IsNullOrWhiteSpace(unlock.Name))
                throw new ArgumentException($"Unlock '{unlock.Id}' requires a name.", nameof(Unlocks));
            if (string.IsNullOrWhiteSpace(unlock.Description))
                throw new ArgumentException($"Unlock '{unlock.Id}' requires a description.", nameof(Unlocks));
        }

        var guideIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in JournalGuideEntries)
        {
            if (entry is null)
                throw new ArgumentException("Journal guide entries cannot contain null values.", nameof(JournalGuideEntries));
            if (string.IsNullOrWhiteSpace(entry.Id) || entry.Id != entry.Id.Trim())
                throw new ArgumentException("Journal guide entry IDs must be non-empty and trimmed.", nameof(JournalGuideEntries));
            if (!guideIds.Add(entry.Id))
                throw new ArgumentException($"Duplicate journal guide entry ID '{entry.Id}'.", nameof(JournalGuideEntries));
            if (string.IsNullOrWhiteSpace(entry.Title))
                throw new ArgumentException($"Journal guide entry '{entry.Id}' requires a title.", nameof(JournalGuideEntries));
            if (string.IsNullOrWhiteSpace(entry.Content))
                throw new ArgumentException($"Journal guide entry '{entry.Id}' requires content.", nameof(JournalGuideEntries));
            if (entry.RequiredUnlockIds.IsDefault)
                throw new ArgumentException($"Journal guide entry '{entry.Id}' requires an unlock ID collection.", nameof(JournalGuideEntries));

            var required = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var unlockId in entry.RequiredUnlockIds)
            {
                if (string.IsNullOrWhiteSpace(unlockId))
                    throw new ArgumentException($"Journal guide entry '{entry.Id}' contains an empty unlock ID.", nameof(JournalGuideEntries));
                if (!required.Add(unlockId))
                    throw new ArgumentException($"Journal guide entry '{entry.Id}' contains duplicate unlock ID '{unlockId}'.", nameof(JournalGuideEntries));
                if (!unlockIds.Contains(unlockId))
                {
                    throw new ArgumentException(
                        $"Journal guide entry '{entry.Id}' references unknown unlock '{unlockId}'.",
                        nameof(JournalGuideEntries));
                }
            }
        }
    }

    private void ValidateRules()
    {
        if (Rules.IsDefault)
            throw new ArgumentException("Rules cannot be default.", nameof(Rules));

        var ruleIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in Rules)
        {
            if (rule is null)
                throw new ArgumentException("Rules cannot contain null values.", nameof(Rules));
            if (string.IsNullOrWhiteSpace(rule.Id) || rule.Id != rule.Id.Trim())
                throw new ArgumentException("Rule IDs must be non-empty and trimmed.", nameof(Rules));
            if (!ruleIds.Add(rule.Id))
                throw new ArgumentException($"Duplicate rule ID '{rule.Id}'.", nameof(Rules));
            if (!Enum.IsDefined(rule.Lifetime))
                throw new ArgumentException($"Rule '{rule.Id}' has an unknown lifetime.", nameof(Rules));
            if (rule.Triggers.IsDefaultOrEmpty)
                throw new ArgumentException($"Rule '{rule.Id}' requires at least one trigger event.", nameof(Rules));

            foreach (var trigger in rule.Triggers)
            {
                if (trigger is null)
                    throw new ArgumentException($"Rule '{rule.Id}' contains a null trigger.", nameof(Rules));
                if (string.IsNullOrWhiteSpace(trigger.Event) || trigger.Event != trigger.Event.Trim())
                {
                    throw new ArgumentException(
                        $"Rule '{rule.Id}' trigger events must be non-empty identifiers.",
                        nameof(Rules));
                }
                if (!EventCatalogue.TryGetEvent(trigger.Event, out var eventDefinition))
                {
                    throw new ArgumentException(
                        $"Rule '{rule.Id}' references unknown event '{trigger.Event}'.",
                        nameof(Rules));
                }
                if (!trigger.Filters.IsDefaultOrEmpty)
                {
                    foreach (var filter in trigger.Filters)
                        ValidateRuleFilter(rule.Id, eventDefinition, filter);
                }
            }

            if (rule.Requirements is not null)
            {
                ValidateConditionShape(
                    rule.Requirements,
                    $"Rule '{rule.Id}' requirements",
                    ConditionContext.Rule);
            }

            if (rule.Effects.IsDefault)
                throw new ArgumentException($"Rule '{rule.Id}' requires an effects collection.", nameof(Rules));
            foreach (var effect in rule.Effects)
            {
                if (effect is null)
                    throw new ArgumentException($"Rule '{rule.Id}' contains a null effect.", nameof(Rules));
                ValidateRuleEffect(rule.Id, effect);
            }
        }

        var milestoneIds = MilestoneIds.ToHashSet(StringComparer.Ordinal);
        foreach (var rule in Rules)
        {
            if (rule.Requirements is not null)
            {
                ValidateConditionReferences(
                    rule.Requirements,
                    $"Rule '{rule.Id}' requirements",
                    milestoneIds);
            }
        }
    }

    private static void ValidateRuleFilter(
        string ruleId,
        EventTypeDefinition eventDefinition,
        EventFilterDefinition? filter)
    {
        if (filter is null)
            throw new ArgumentException($"Rule '{ruleId}' contains a null event filter.", nameof(Rules));
        if (string.IsNullOrWhiteSpace(filter.Property) || filter.Property != filter.Property.Trim())
        {
            throw new ArgumentException(
                $"Rule '{ruleId}' filter properties must be non-empty identifiers.",
                nameof(Rules));
        }

        var property = eventDefinition.Properties.FirstOrDefault(candidate =>
            string.Equals(candidate.Name, filter.Property, StringComparison.Ordinal));
        if (property is null)
        {
            throw new ArgumentException(
                $"Rule '{ruleId}' references unknown filter property '{filter.Property}' on event '{eventDefinition.Id}'.",
                nameof(Rules));
        }
        if (!Enum.IsDefined(filter.Operator) || !property.Operators.Contains(filter.Operator))
        {
            throw new ArgumentException(
                $"Rule '{ruleId}' uses unsupported operator '{filter.Operator}' for property '{filter.Property}' on event '{eventDefinition.Id}'.",
                nameof(Rules));
        }
        if (filter.Comparison is { } comparison)
        {
            if (!Enum.IsDefined(comparison))
            {
                throw new ArgumentException(
                    $"Rule '{ruleId}' filter for property '{filter.Property}' has an unknown string comparison.",
                    nameof(Rules));
            }
            if (!property.AllowsStringComparison || property.Type != RuleFieldType.String)
            {
                throw new ArgumentException(
                    $"Rule '{ruleId}' filter for non-string property '{filter.Property}' on event '{eventDefinition.Id}' cannot specify a comparison.",
                    nameof(Rules));
            }
        }

        if (filter.Operator == RuleFilterOperator.In)
        {
            if (filter.Value is not null)
            {
                throw new ArgumentException(
                    $"Rule '{ruleId}' filter for property '{filter.Property}' with operator 'In' must use 'values' instead of 'value'.",
                    nameof(Rules));
            }
            if (filter.Values.IsDefaultOrEmpty)
            {
                throw new ArgumentException(
                    $"Rule '{ruleId}' filter for property '{filter.Property}' with operator 'In' requires at least one value.",
                    nameof(Rules));
            }
            foreach (var value in filter.Values)
            {
                if (value is null)
                {
                    throw new ArgumentException(
                        $"Rule '{ruleId}' filter for property '{filter.Property}' contains a null value.",
                        nameof(Rules));
                }
                ValidateRuleFilterValue(ruleId, eventDefinition, property, value);
            }
            return;
        }

        if (filter.Value is null)
        {
            throw new ArgumentException(
                $"Rule '{ruleId}' filter for property '{filter.Property}' with operator '{filter.Operator}' requires a value.",
                nameof(Rules));
        }
        if (!filter.Values.IsDefaultOrEmpty)
        {
            throw new ArgumentException(
                $"Rule '{ruleId}' filter for property '{filter.Property}' uses 'values' only with operator 'In'.",
                nameof(Rules));
        }
        ValidateRuleFilterValue(ruleId, eventDefinition, property, filter.Value);
    }

    private static void ValidateRuleFilterValue(
        string ruleId,
        EventTypeDefinition eventDefinition,
        EventPropertyDefinition property,
        RuleFilterValue value)
    {
        switch (property.Type)
        {
            case RuleFieldType.Boolean:
                if (value is not RuleBooleanFilterValue)
                    throw IncompatibleFilterValue(ruleId, eventDefinition, property, value);
                break;
            case RuleFieldType.String:
                if (value is not RuleStringFilterValue text)
                    throw IncompatibleFilterValue(ruleId, eventDefinition, property, value);
                if (!property.AllowedValues.IsDefaultOrEmpty &&
                    !property.AllowedValues.Contains(text.Value, StringComparer.Ordinal))
                {
                    throw new ArgumentException(
                        $"Rule '{ruleId}' filter value '{text.Value}' is not allowed for property '{property.Name}' on event '{eventDefinition.Id}'.",
                        nameof(Rules));
                }
                break;
            case RuleFieldType.Integer:
                if (value is not RuleNumberFilterValue integer || decimal.Truncate(integer.Value) != integer.Value)
                    throw IncompatibleFilterValue(ruleId, eventDefinition, property, value);
                break;
            case RuleFieldType.Number:
                if (value is not RuleNumberFilterValue)
                    throw IncompatibleFilterValue(ruleId, eventDefinition, property, value);
                break;
            default:
                throw IncompatibleFilterValue(ruleId, eventDefinition, property, value);
        }
    }

    private static ArgumentException IncompatibleFilterValue(
        string ruleId,
        EventTypeDefinition eventDefinition,
        EventPropertyDefinition property,
        RuleFilterValue value) =>
        new(
            $"Rule '{ruleId}' filter value of type '{value.GetType().Name}' is incompatible with property '{property.Name}' on event '{eventDefinition.Id}'.",
            nameof(Rules));

    private void ValidateRuleEffect(string ruleId, RuleEffect effect)
    {
        if (!EffectCatalogue.TryGetDefinition(effect, out var definition))
        {
            throw new ArgumentException(
                $"Rule '{ruleId}' uses unknown effect type '{effect.GetType().Name}'.",
                nameof(Rules));
        }

        switch (effect)
        {
            case NullByte.Core.Gameplay.EventRules.GrantUnlockEffect grantUnlock:
                RequireRuleEffectReference(ruleId, definition.Id, "unlockId", grantUnlock.UnlockId);
                if (FindUnlock(grantUnlock.UnlockId) is null)
                {
                    throw new ArgumentException(
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown unlock '{grantUnlock.UnlockId}'.",
                        nameof(Rules));
                }
                break;
            case LogEntryEffect logEntry:
                RequireRuleEffectReference(ruleId, definition.Id, "entryId", logEntry.EntryId);
                if (FindNarrativeEntry(logEntry.EntryId) is null)
                {
                    throw new ArgumentException(
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown narrative entry '{logEntry.EntryId}'.",
                        nameof(Rules));
                }
                break;
            case RecordDiscoveryEffect recordDiscovery:
                RequireRuleEffectReference(ruleId, definition.Id, "discoveryId", recordDiscovery.DiscoveryId);
                if (FindDiscovery(recordDiscovery.DiscoveryId) is null)
                {
                    throw new ArgumentException(
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown discovery '{recordDiscovery.DiscoveryId}'.",
                        nameof(Rules));
                }
                break;
            case QueueDialogueSceneEffect queueDialogue:
                RequireRuleEffectReference(ruleId, definition.Id, "entryId", queueDialogue.EntryId);
                if (FindDialogueEntry(queueDialogue.EntryId) is null)
                {
                    throw new ArgumentException(
                        $"Rule '{ruleId}' effect '{definition.Id}' references unknown dialogue entry '{queueDialogue.EntryId}'.",
                        nameof(Rules));
                }
                break;
            case EvaluateFactionInvitationsEffect:
                break;
            default:
                throw new ArgumentException(
                    $"Rule '{ruleId}' uses unknown effect type '{effect.GetType().Name}'.",
                    nameof(Rules));
        }
    }

    private static void RequireRuleEffectReference(
        string ruleId,
        string effectId,
        string property,
        string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim())
        {
            throw new ArgumentException(
                $"Rule '{ruleId}' effect '{effectId}' requires a non-empty trimmed '{property}'.",
                nameof(Rules));
        }
    }

    private void ValidateNarrativeConditions()
    {
        var milestoneIds = MilestoneIds.ToHashSet(StringComparer.Ordinal);
        foreach (var entry in Dialogues)
        {
            if (entry.Requirements is not null)
            {
                ValidateConditionReferences(
                    entry.Requirements,
                    $"Dialogue entry '{entry.Id}' requirements",
                    milestoneIds);
            }
            foreach (var node in entry.Nodes)
            {
                if (node.Additions.IsDefault)
                    continue;
                foreach (var addition in node.Additions)
                {
                    ValidateConditionReferences(
                        addition.Condition,
                        $"Dialogue entry '{entry.Id}' addition '{addition.Id}'",
                        milestoneIds);
                }
            }
        }
    }

    private void ValidateConditionReferences(
        NarrativeCondition condition,
        string owner,
        IReadOnlySet<string> milestoneIds)
    {
        switch (condition)
        {
            case AllOfCondition allOf:
                foreach (var child in allOf.Conditions)
                    ValidateConditionReferences(child, owner, milestoneIds);
                break;
            case AnyOfCondition anyOf:
                foreach (var child in anyOf.Conditions)
                    ValidateConditionReferences(child, owner, milestoneIds);
                break;
            case NotCondition not:
                ValidateConditionReferences(not.Condition, owner, milestoneIds);
                break;
            case MilestoneCompletedCondition milestone:
                if (!milestoneIds.Contains(milestone.MilestoneId))
                    throw new ArgumentException($"{owner} references unknown milestone '{milestone.MilestoneId}'.", nameof(Dialogues));
                break;
            case DialogueEntryCompletedCondition completed:
                if (FindDialogueEntry(completed.EntryId) is null)
                    throw new ArgumentException($"{owner} references unknown dialogue entry '{completed.EntryId}'.", nameof(Dialogues));
                break;
            case DialogueChoiceRecordedCondition choice:
                var choiceEntry = FindDialogueEntry(choice.EntryId)
                    ?? throw new ArgumentException($"{owner} references unknown dialogue entry '{choice.EntryId}'.", nameof(Dialogues));
                if (!choiceEntry.Nodes.Any(node =>
                        node.Replies.Any(reply =>
                            string.Equals(reply.Id, choice.ReplyId, StringComparison.OrdinalIgnoreCase))))
                {
                    throw new ArgumentException(
                        $"{owner} references unknown reply '{choice.ReplyId}' in dialogue entry '{choice.EntryId}'.",
                        nameof(Dialogues));
                }
                break;
            case DiscoveryReadCondition discovery:
                if (FindDiscovery(discovery.DiscoveryId) is null)
                    throw new ArgumentException($"{owner} references unknown discovery '{discovery.DiscoveryId}'.", nameof(Dialogues));
                break;
            case CapabilityAvailableCondition capability:
                if (FindUnlock(capability.CapabilityId) is null)
                    throw new ArgumentException($"{owner} references unknown capability '{capability.CapabilityId}'.", nameof(Dialogues));
                break;
            case ProgramOwnedCondition program:
                if (FindProgram(program.ProgramId) is null)
                    throw new ArgumentException($"{owner} references unknown program '{program.ProgramId}'.", nameof(Dialogues));
                break;
            case FactionInvitationEligibleCondition:
                break;
            default:
                throw new ArgumentException($"{owner} uses an unknown condition type.", nameof(Dialogues));
        }
    }

    private void ValidateProgramContent()
    {
        if (Programs.IsDefault)
            throw new ArgumentException("Programs cannot be default.", nameof(Programs));

        var programIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var program in Programs)
        {
            if (program is null)
                throw new ArgumentException("Programs cannot contain null values.", nameof(Programs));
            if (string.IsNullOrWhiteSpace(program.Id) || program.Id != program.Id.Trim())
                throw new ArgumentException("Program IDs must be non-empty and trimmed.", nameof(Programs));
            if (!programIds.Add(program.Id))
                throw new ArgumentException($"Duplicate program ID '{program.Id}'.", nameof(Programs));
            if (string.IsNullOrWhiteSpace(program.Name))
                throw new ArgumentException($"Program '{program.Id}' requires a name.", nameof(Programs));
            if (string.IsNullOrWhiteSpace(program.Description))
                throw new ArgumentException($"Program '{program.Id}' requires a description.", nameof(Programs));
            if (string.IsNullOrWhiteSpace(program.Tagline))
                throw new ArgumentException($"Program '{program.Id}' requires a tagline.", nameof(Programs));
            if (!Enum.IsDefined(program.Category))
                throw new ArgumentException($"Program '{program.Id}' has an unknown category.", nameof(Programs));
            if (program.Price < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Programs),
                    $"Program '{program.Id}' price cannot be negative.");
            }
            if (program.Effects.IsDefaultOrEmpty)
                throw new ArgumentException($"Program '{program.Id}' requires at least one effect.", nameof(Programs));

            var openedPorts = new HashSet<ServerPort>();
            var grantedUnlocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var effect in program.Effects)
            {
                switch (effect)
                {
                    case null:
                        throw new ArgumentException(
                            $"Program '{program.Id}' contains a null effect.",
                            nameof(Programs));
                    case OpenServerPortEffect openPort:
                        if (!Enum.IsDefined(openPort.Port))
                        {
                            throw new ArgumentException(
                                $"Program '{program.Id}' has an unknown port.",
                                nameof(Programs));
                        }
                        if (!openedPorts.Add(openPort.Port))
                        {
                            throw new ArgumentException(
                                $"Program '{program.Id}' contains duplicate port '{openPort.Port}'.",
                                nameof(Programs));
                        }
                        break;
                    case NullByte.Core.Gameplay.Programs.GrantUnlockEffect grant:
                        if (string.IsNullOrWhiteSpace(grant.UnlockId))
                            throw new ArgumentException($"Program '{program.Id}' requires a non-empty unlock ID.", nameof(Programs));
                        if (!grantedUnlocks.Add(grant.UnlockId))
                            throw new ArgumentException($"Program '{program.Id}' contains duplicate unlock '{grant.UnlockId}'.", nameof(Programs));
                        break;
                    default:
                        throw new ArgumentException(
                            $"Program '{program.Id}' has an unsupported effect type.",
                            nameof(Programs));
                }
            }
        }
    }

    private void ValidateFacilitiesAndCourses()
    {
        var facilityKinds = new Dictionary<string, FacilityKind>(StringComparer.OrdinalIgnoreCase);
        foreach (var facility in Facilities)
        {
            if (facility is null)
                throw new ArgumentException("Facilities cannot contain null values.", nameof(Facilities));
            if (string.IsNullOrWhiteSpace(facility.Id) || facility.Id != facility.Id.Trim())
                throw new ArgumentException("Facility IDs must be non-empty and trimmed.", nameof(Facilities));
            if (!facilityKinds.TryAdd(facility.Id, facility.Kind))
                throw new ArgumentException($"Duplicate facility ID '{facility.Id}'.", nameof(Facilities));
            if (!Enum.IsDefined(facility.Kind))
                throw new ArgumentException($"Facility '{facility.Id}' has an unknown kind.", nameof(Facilities));
            if (string.IsNullOrWhiteSpace(facility.Name))
                throw new ArgumentException($"Facility '{facility.Id}' requires a name.", nameof(Facilities));
            if (!double.IsFinite(facility.ExperienceMultiplier) || facility.ExperienceMultiplier <= 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Facilities),
                    $"Facility '{facility.Id}' experience multiplier must be finite and positive.");
            }
            if (facility.CostMultiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Facilities),
                    $"Facility '{facility.Id}' cost multiplier must be positive.");
            }
        }

        var courseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var course in Courses)
        {
            if (course is null)
                throw new ArgumentException("Courses cannot contain null values.", nameof(Courses));
            if (string.IsNullOrWhiteSpace(course.Id) || course.Id != course.Id.Trim())
                throw new ArgumentException("Course IDs must be non-empty and trimmed.", nameof(Courses));
            if (!courseIds.Add(course.Id))
                throw new ArgumentException($"Duplicate course ID '{course.Id}'.", nameof(Courses));
            if (!Enum.IsDefined(course.Kind))
                throw new ArgumentException($"Course '{course.Id}' has an unknown kind.", nameof(Courses));
            if (string.IsNullOrWhiteSpace(course.Name))
                throw new ArgumentException($"Course '{course.Id}' requires a name.", nameof(Courses));
            if (course.CostPerSecond < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Courses),
                    $"Course '{course.Id}' cost per second cannot be negative.");
            }
            ValidateSkillRates(course.ExperiencePerSecond, $"Course '{course.Id}'", nameof(Courses));

            var allowedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (course.AllowedFacilityIds.IsDefault)
                continue;
            foreach (var facilityId in course.AllowedFacilityIds)
            {
                if (string.IsNullOrWhiteSpace(facilityId))
                    throw new ArgumentException($"Course '{course.Id}' contains an empty allowed facility ID.", nameof(Courses));
                if (!allowedIds.Add(facilityId))
                    throw new ArgumentException(
                        $"Course '{course.Id}' contains duplicate allowed facility ID '{facilityId}'.", nameof(Courses));
                if (!facilityKinds.TryGetValue(facilityId, out var facilityKind))
                {
                    throw new ArgumentException(
                        $"Course '{course.Id}' references unknown facility '{facilityId}'.", nameof(Courses));
                }
                if (facilityKind != course.Kind)
                {
                    throw new ArgumentException(
                        $"Course '{course.Id}' kind '{course.Kind}' does not match facility '{facilityId}' kind '{facilityKind}'.",
                        nameof(Courses));
                }
            }
        }
    }

    private HashSet<string> ValidateCompaniesAndCollectIds()
    {
        var companyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var company in Companies)
        {
            if (company is null)
                throw new ArgumentException("Companies cannot contain null values.", nameof(Companies));
            if (string.IsNullOrWhiteSpace(company.Id) || company.Id != company.Id.Trim())
                throw new ArgumentException("Company IDs must be non-empty and trimmed.", nameof(Companies));
            if (!companyIds.Add(company.Id))
                throw new ArgumentException($"Duplicate company ID '{company.Id}'.", nameof(Companies));
            if (string.IsNullOrWhiteSpace(company.Name))
                throw new ArgumentException($"Company '{company.Id}' requires a name.", nameof(Companies));
            if (company.Careers.IsDefaultOrEmpty)
                throw new ArgumentException($"Company '{company.Id}' requires at least one career.", nameof(Companies));

            var careerIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rankIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var career in company.Careers)
            {
                if (career is null)
                    throw new ArgumentException($"Company '{company.Id}' contains a null career.", nameof(Companies));
                if (string.IsNullOrWhiteSpace(career.Id) || career.Id != career.Id.Trim())
                    throw new ArgumentException($"Company '{company.Id}' career IDs must be non-empty and trimmed.", nameof(Companies));
                if (!careerIds.Add(career.Id))
                    throw new ArgumentException($"Company '{company.Id}' contains duplicate career ID '{career.Id}'.", nameof(Companies));
                if (string.IsNullOrWhiteSpace(career.Name))
                    throw new ArgumentException($"Company '{company.Id}' career '{career.Id}' requires a name.", nameof(Companies));
                if (career.Ranks.IsDefaultOrEmpty)
                    throw new ArgumentException($"Company '{company.Id}' career '{career.Id}' requires at least one rank.", nameof(Companies));

                foreach (var rank in career.Ranks)
                {
                    if (rank is null)
                        throw new ArgumentException($"Company '{company.Id}' career '{career.Id}' contains a null rank.", nameof(Companies));
                    if (string.IsNullOrWhiteSpace(rank.Id) || rank.Id != rank.Id.Trim())
                        throw new ArgumentException($"Company '{company.Id}' rank IDs must be non-empty and trimmed.", nameof(Companies));
                    if (!rankIds.Add(rank.Id))
                        throw new ArgumentException($"Company '{company.Id}' contains duplicate rank ID '{rank.Id}'.", nameof(Companies));
                    if (string.IsNullOrWhiteSpace(rank.Name))
                        throw new ArgumentException($"Company '{company.Id}' rank '{rank.Id}' requires a name.", nameof(Companies));
                    if (rank.SalaryPerSecond < 0m)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(Companies),
                            $"Company '{company.Id}' rank '{rank.Id}' salary cannot be negative.");
                    }
                    if (!double.IsFinite(rank.ReputationPerSecond) || rank.ReputationPerSecond < 0d)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(Companies),
                            $"Company '{company.Id}' rank '{rank.Id}' reputation rate must be finite and non-negative.");
                    }
                    if (!double.IsFinite(rank.ReputationSkillFloor) || rank.ReputationSkillFloor < 0d)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(Companies),
                            $"Company '{company.Id}' rank '{rank.Id}' reputation skill floor must be finite and non-negative.");
                    }
                    if (!double.IsFinite(rank.RequiredCompanyReputation) || rank.RequiredCompanyReputation < 0d)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(Companies),
                            $"Company '{company.Id}' rank '{rank.Id}' required company reputation must be finite and non-negative.");
                    }
                    ValidateSkillRates(rank.ExperiencePerSecond, $"Company '{company.Id}' rank '{rank.Id}'", nameof(Companies));
                    ValidateSkillWeights(rank.ReputationWeights, $"Company '{company.Id}' rank '{rank.Id}' reputation weights", nameof(Companies));
                    ValidateSkillLevels(rank.RequiredSkills, $"Company '{company.Id}' rank '{rank.Id}'", nameof(Companies));
                }
            }
        }

        return companyIds;
    }

    private void ValidateCompanyRankRequirements(HashSet<string> companyIds)
    {
        foreach (var company in Companies)
        {
            foreach (var career in company.Careers)
            {
                foreach (var rank in career.Ranks)
                {
                    ValidateRequirementMapSkills(
                        rank.RequiredSkills,
                        $"Company '{company.Id}' rank '{rank.Id}'",
                        nameof(Companies));
                }
            }
        }
    }

    private void ValidateCrimes()
    {
        var crimeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var crime in Crimes)
        {
            if (crime is null)
                throw new ArgumentException("Crimes cannot contain null values.", nameof(Crimes));
            if (string.IsNullOrWhiteSpace(crime.Id) || crime.Id != crime.Id.Trim())
                throw new ArgumentException("Crime IDs must be non-empty and trimmed.", nameof(Crimes));
            if (!crimeIds.Add(crime.Id))
                throw new ArgumentException($"Duplicate crime ID '{crime.Id}'.", nameof(Crimes));
            if (string.IsNullOrWhiteSpace(crime.Name))
                throw new ArgumentException($"Crime '{crime.Id}' requires a name.", nameof(Crimes));
            if (crime.Duration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(Crimes), $"Crime '{crime.Id}' duration must be positive.");
            if (crime.MoneyReward < 0m)
                throw new ArgumentOutOfRangeException(nameof(Crimes), $"Crime '{crime.Id}' money reward cannot be negative.");
            if (!double.IsFinite(crime.Difficulty) || crime.Difficulty <= 0d)
                throw new ArgumentOutOfRangeException(nameof(Crimes), $"Crime '{crime.Id}' difficulty must be finite and positive.");
            ValidateSkillRates(crime.Experience, $"Crime '{crime.Id}' experience", nameof(Crimes));
            ValidateSkillWeights(crime.SuccessWeights, $"Crime '{crime.Id}' success weights", nameof(Crimes));
        }
    }

    private void ValidateFactionContent(
        HashSet<string> companyIds,
        IReadOnlyCollection<string>? knownServerHostnames)
    {
        var factionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var faction in Factions)
        {
            if (faction is null)
                throw new ArgumentException("Factions cannot contain null values.", nameof(Factions));
            if (string.IsNullOrWhiteSpace(faction.Id) || faction.Id != faction.Id.Trim())
                throw new ArgumentException("Faction IDs must be non-empty and trimmed.", nameof(Factions));
            if (!factionIds.Add(faction.Id))
                throw new ArgumentException($"Duplicate faction ID '{faction.Id}'.", nameof(Factions));
            if (string.IsNullOrWhiteSpace(faction.Name))
                throw new ArgumentException($"Faction '{faction.Id}' requires a name.", nameof(Factions));
            if (string.IsNullOrWhiteSpace(faction.Description))
                throw new ArgumentException($"Faction '{faction.Id}' requires a description.", nameof(Factions));
            if (faction.Requirements is null)
                throw new ArgumentException($"Faction '{faction.Id}' requires requirements.", nameof(Factions));
            ValidateRequirements(
                faction.Requirements,
                $"Faction '{faction.Id}'",
                nameof(Factions),
                companyIds,
                knownServerHostnames);
            if (faction.WorkKinds.IsDefaultOrEmpty)
                throw new ArgumentException($"Faction '{faction.Id}' requires at least one work kind.", nameof(Factions));

            var workKinds = new HashSet<FactionWorkKind>();
            foreach (var workKind in faction.WorkKinds)
            {
                if (!Enum.IsDefined(workKind))
                    throw new ArgumentException($"Faction '{faction.Id}' has an unknown work kind.", nameof(Factions));
                if (!workKinds.Add(workKind))
                    throw new ArgumentException($"Faction '{faction.Id}' contains duplicate work kind '{workKind}'.", nameof(Factions));
            }
        }

        foreach (var faction in Factions)
        {
            var enemies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (faction.Enemies.IsDefault)
                continue;
            foreach (var enemyId in faction.Enemies)
            {
                if (string.IsNullOrWhiteSpace(enemyId))
                    throw new ArgumentException($"Faction '{faction.Id}' contains an empty enemy ID.", nameof(Factions));
                if (string.Equals(enemyId, faction.Id, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Faction '{faction.Id}' cannot be its own enemy.", nameof(Factions));
                if (!enemies.Add(enemyId))
                    throw new ArgumentException($"Faction '{faction.Id}' contains duplicate enemy '{enemyId}'.", nameof(Factions));
                if (!factionIds.Contains(enemyId))
                    throw new ArgumentException($"Faction '{faction.Id}' references unknown enemy '{enemyId}'.", nameof(Factions));
            }
        }
    }

    private void ValidateAugmentationContent()
    {
        var augmentationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var factionIds = Factions
            .Where(faction => faction is not null)
            .Select(faction => faction.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var augmentation in Augmentations)
        {
            if (augmentation is null)
                throw new ArgumentException("Augmentations cannot contain null values.", nameof(Augmentations));
            if (string.IsNullOrWhiteSpace(augmentation.Id) || augmentation.Id != augmentation.Id.Trim())
                throw new ArgumentException("Augmentation IDs must be non-empty and trimmed.", nameof(Augmentations));
            if (!augmentationIds.Add(augmentation.Id))
                throw new ArgumentException($"Duplicate augmentation ID '{augmentation.Id}'.", nameof(Augmentations));
            if (string.IsNullOrWhiteSpace(augmentation.Name))
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires a name.", nameof(Augmentations));
            if (string.IsNullOrWhiteSpace(augmentation.Description))
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires a description.", nameof(Augmentations));
            if (augmentation.BasePrice < 0m)
                throw new ArgumentOutOfRangeException(nameof(Augmentations), $"Augmentation '{augmentation.Id}' price cannot be negative.");
            if (!double.IsFinite(augmentation.BaseReputation) || augmentation.BaseReputation < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Augmentations),
                    $"Augmentation '{augmentation.Id}' reputation requirement must be finite and non-negative.");
            }
            if (augmentation.Effects is null || augmentation.Effects.IsEmpty)
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires at least one effect.", nameof(Augmentations));
            foreach (var effect in augmentation.Effects)
            {
                if (!Enum.IsDefined(effect.Key))
                    throw new ArgumentException($"Augmentation '{augmentation.Id}' has an unknown effect.", nameof(Augmentations));
                if (!double.IsFinite(effect.Value) || effect.Value <= 0d)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(Augmentations),
                        $"Augmentation '{augmentation.Id}' effect '{effect.Key}' must be finite and positive.");
                }
            }

            var sellers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!augmentation.SellerFactionIds.IsDefault)
            {
                foreach (var factionId in augmentation.SellerFactionIds)
                {
                    if (string.IsNullOrWhiteSpace(factionId))
                        throw new ArgumentException($"Augmentation '{augmentation.Id}' contains an empty seller faction ID.", nameof(Augmentations));
                    if (!sellers.Add(factionId))
                        throw new ArgumentException($"Augmentation '{augmentation.Id}' contains duplicate seller '{factionId}'.", nameof(Augmentations));
                    if (!factionIds.Contains(factionId))
                        throw new ArgumentException($"Augmentation '{augmentation.Id}' references unknown seller '{factionId}'.", nameof(Augmentations));
                }
            }

            if (!augmentation.Repeatable && sellers.Count == 0)
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires at least one seller faction.", nameof(Augmentations));
        }

        foreach (var augmentation in Augmentations)
        {
            var prerequisites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (augmentation.Prerequisites.IsDefault)
                continue;
            foreach (var prerequisiteId in augmentation.Prerequisites)
            {
                if (string.IsNullOrWhiteSpace(prerequisiteId))
                    throw new ArgumentException($"Augmentation '{augmentation.Id}' contains an empty prerequisite ID.", nameof(Augmentations));
                if (string.Equals(prerequisiteId, augmentation.Id, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Augmentation '{augmentation.Id}' cannot require itself.", nameof(Augmentations));
                if (!prerequisites.Add(prerequisiteId))
                    throw new ArgumentException(
                        $"Augmentation '{augmentation.Id}' contains duplicate prerequisite '{prerequisiteId}'.", nameof(Augmentations));
                if (!augmentationIds.Contains(prerequisiteId))
                {
                    throw new ArgumentException(
                        $"Augmentation '{augmentation.Id}' references unknown prerequisite '{prerequisiteId}'.", nameof(Augmentations));
                }
            }
        }
    }

    private void ValidateHardwareContent()
    {
        var hardwareIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hardware in Hardware)
        {
            if (hardware is null)
                throw new ArgumentException("Hardware cannot contain null values.", nameof(Hardware));
            if (string.IsNullOrWhiteSpace(hardware.Id) || hardware.Id != hardware.Id.Trim())
                throw new ArgumentException("Hardware IDs must be non-empty and trimmed.", nameof(Hardware));
            if (!hardwareIds.Add(hardware.Id))
                throw new ArgumentException($"Duplicate hardware ID '{hardware.Id}'.", nameof(Hardware));
            if (string.IsNullOrWhiteSpace(hardware.Name))
                throw new ArgumentException($"Hardware '{hardware.Id}' requires a name.", nameof(Hardware));
            if (string.IsNullOrWhiteSpace(hardware.Description))
                throw new ArgumentException($"Hardware '{hardware.Id}' requires a description.", nameof(Hardware));
            if (hardware.Price < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Hardware),
                    $"Hardware '{hardware.Id}' price cannot be negative.");
            }
            if (!Enum.IsDefined(hardware.OwnershipScope))
                throw new ArgumentException($"Hardware '{hardware.Id}' has an unknown ownership scope.", nameof(Hardware));
            if (hardware.Effects.IsDefaultOrEmpty)
                throw new ArgumentException($"Hardware '{hardware.Id}' requires at least one effect.", nameof(Hardware));

            foreach (var effect in hardware.Effects)
            {
                switch (effect)
                {
                    case null:
                        throw new ArgumentException(
                            $"Hardware '{hardware.Id}' contains a null effect.",
                            nameof(Hardware));
                    case UnlockPresentationEffect unlockPresentation:
                        if (string.IsNullOrWhiteSpace(unlockPresentation.FeatureId))
                        {
                            throw new ArgumentException(
                                $"Hardware '{hardware.Id}' requires a non-empty presentation feature ID.",
                                nameof(Hardware));
                        }
                        break;
                    case GrantGameplayUnlockEffect grantUnlock:
                        if (string.IsNullOrWhiteSpace(grantUnlock.UnlockId))
                        {
                            throw new ArgumentException(
                                $"Hardware '{hardware.Id}' requires a non-empty gameplay unlock ID.",
                                nameof(Hardware));
                        }
                        break;
                    default:
                        throw new ArgumentException(
                            $"Hardware '{hardware.Id}' has an unsupported effect type.",
                            nameof(Hardware));
                }
            }
        }

        foreach (var hardware in Hardware)
        {
            var prerequisites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (hardware.Prerequisites.IsDefault)
                continue;
            foreach (var prerequisiteId in hardware.Prerequisites)
            {
                if (string.IsNullOrWhiteSpace(prerequisiteId))
                    throw new ArgumentException($"Hardware '{hardware.Id}' contains an empty prerequisite ID.", nameof(Hardware));
                if (string.Equals(prerequisiteId, hardware.Id, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Hardware '{hardware.Id}' cannot require itself.", nameof(Hardware));
                if (!prerequisites.Add(prerequisiteId))
                {
                    throw new ArgumentException(
                        $"Hardware '{hardware.Id}' contains duplicate prerequisite '{prerequisiteId}'.",
                        nameof(Hardware));
                }
                if (!hardwareIds.Contains(prerequisiteId))
                {
                    throw new ArgumentException(
                        $"Hardware '{hardware.Id}' references unknown prerequisite '{prerequisiteId}'.",
                        nameof(Hardware));
                }
            }
        }
    }

    private static void ValidateSkillRates(
        ImmutableDictionary<string, double>? rates,
        string owner,
        string parameterName)
    {
        if (rates is null || rates.IsEmpty)
            throw new ArgumentException($"{owner} requires at least one skill rate.", parameterName);
        foreach (var (skillId, rate) in rates)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"{owner} references unknown skill '{skillId}'.", parameterName);
            if (!double.IsFinite(rate) || rate < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    $"{owner} skill rate for '{skillId}' must be finite and non-negative.");
            }
        }
    }

    private static void ValidateSkillWeights(
        ImmutableDictionary<string, double>? weights,
        string owner,
        string parameterName)
    {
        if (weights is null || weights.IsEmpty)
            throw new ArgumentException($"{owner} requires at least one skill weight.", parameterName);
        var total = 0d;
        foreach (var (skillId, weight) in weights)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"{owner} references unknown skill '{skillId}'.", parameterName);
            if (!double.IsFinite(weight) || weight < 0d)
                throw new ArgumentOutOfRangeException(parameterName, $"{owner} skill weight for '{skillId}' must be finite and non-negative.");
            total += weight;
        }
        if (!double.IsFinite(total) || total <= 0d)
            throw new ArgumentException($"{owner} requires at least one positive skill weight.", parameterName);
    }

    private static void ValidateSkillLevels(
        ImmutableDictionary<string, int>? levels,
        string owner,
        string parameterName) =>
        ValidateRequirementMapSkills(levels, owner, parameterName);

    private static void ValidateRequirementMapSkills(
        ImmutableDictionary<string, int>? levels,
        string owner,
        string parameterName)
    {
        if (levels is null)
            throw new ArgumentException($"{owner} requires a skill map.", parameterName);
        foreach (var (skillId, level) in levels)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"{owner} references unknown skill '{skillId}'.", parameterName);
            if (level < 0)
                throw new ArgumentOutOfRangeException(parameterName, $"{owner} skill requirements cannot be negative.");
        }
    }

    private static void ValidateRequirements(
        Requirements requirements,
        string owner,
        string parameterName,
        HashSet<string> companyIds,
        IReadOnlyCollection<string>? knownServerHostnames)
    {
        if (requirements.Skills is null)
            throw new ArgumentException($"{owner} requirements require a skill map.", parameterName);
        ValidateRequirementMapSkills(requirements.Skills, owner, parameterName);
        if (requirements.Money < 0m)
            throw new ArgumentOutOfRangeException(parameterName, $"{owner} money requirements cannot be negative.");
        if (requirements.InstalledAugmentations < 0)
            throw new ArgumentOutOfRangeException(parameterName, $"{owner} augmentation requirements cannot be negative.");

        var knownHostnames = knownServerHostnames?
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var seenServers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!requirements.BackdooredServers.IsDefault)
        {
            foreach (var hostname in requirements.BackdooredServers)
            {
                if (string.IsNullOrWhiteSpace(hostname) || hostname != hostname.Trim())
                    throw new ArgumentException($"{owner} contains an invalid backdoored server hostname.", parameterName);
                if (!seenServers.Add(hostname))
                    throw new ArgumentException($"{owner} contains duplicate backdoored server '{hostname}'.", parameterName);
                if (knownHostnames is not null && !knownHostnames.Contains(hostname))
                    throw new ArgumentException($"{owner} references unknown server '{hostname}'.", parameterName);
            }
        }

        var reputation = requirements.CompanyReputationRequirements;
        foreach (var (companyId, threshold) in reputation)
        {
            if (string.IsNullOrWhiteSpace(companyId) || companyId != companyId.Trim())
                throw new ArgumentException($"{owner} contains an invalid company reputation company ID.", parameterName);
            if (!companyIds.Contains(companyId))
                throw new ArgumentException($"{owner} references unknown company '{companyId}'.", parameterName);
            if (!double.IsFinite(threshold) || threshold < 0d)
                throw new ArgumentOutOfRangeException(parameterName, $"{owner} company reputation requirements must be finite and non-negative.");
        }
    }
}
