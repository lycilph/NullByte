using NullByte.Content.Conditions;
using NullByte.Content.Facts;
using NullByte.Content.Progression;

namespace NullByte.Content.Narrative;

/// <summary>Validates authored narrative events, discoveries and dialogue as one content set.</summary>
public sealed class NarrativeContentValidator
{
    private readonly ConditionDefinitionValidator conditionValidator = new();

    public IReadOnlyList<NarrativeContentValidationError> Validate(
        NarrativeEventContentDefinition events,
        DiscoveryContentDefinition discoveries,
        DialogueContentDefinition dialogue,
        ProgressionContentDefinition progression)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(discoveries);
        ArgumentNullException.ThrowIfNull(dialogue);
        ArgumentNullException.ThrowIfNull(progression);

        List<NarrativeContentValidationError> errors = [];
        HashSet<string> allContentIds = new(StringComparer.Ordinal);
        HashSet<string> milestoneIds = CollectIds(progression.Milestones, item => item.Id);
        HashSet<string> capabilityIds = CollectIds(progression.Capabilities, item => item.Id);
        HashSet<string> programIds = CollectIds(progression.Programs, item => item.Id);
        HashSet<string> discoveryIds = new(StringComparer.Ordinal);
        HashSet<string> dialogueEntryIds = new(StringComparer.Ordinal);
        Dictionary<string, HashSet<string>> replyIdsByEntry = new(StringComparer.Ordinal);

        RegisterProgressionIds(progression);
        ValidateEvents();
        ValidateDiscoveries();
        ValidateDialogue();
        ValidateDialogueConditionReferences();

        return errors;

        void RegisterProgressionIds(ProgressionContentDefinition content)
        {
            RegisterIds(content.Capabilities, "capabilities");
            RegisterIds(content.Systems, "systems");
            RegisterIds(content.Milestones, "milestones");
            RegisterIds(content.Programs, "programs");
        }

        void RegisterIds<T>(IReadOnlyList<T?>? definitions, string path) where T : class
        {
            if (definitions is null)
                return;

            for (var index = 0; index < definitions.Count; index++)
            {
                var definition = definitions[index];
                if (definition is null)
                    continue;

                var id = definition switch
                {
                    CapabilityDefinition capability => capability.Id,
                    SystemDefinition system => system.Id,
                    MilestoneDefinition milestone => milestone.Id,
                    ProgramDefinition program => program.Id,
                    _ => string.Empty
                };

                RegisterContentId(id, $"{path}[{index}].id");
            }
        }

        void ValidateEvents()
        {
            if (events.Events is null)
            {
                Add("narrative.collection.required", "events", "The event collection is required.");
                return;
            }

            for (var index = 0; index < events.Events.Count; index++)
            {
                var item = events.Events[index];
                var path = $"events[{index}]";
                if (item is null)
                {
                    Add("narrative.definition.required", path, "A narrative event definition is required.");
                    continue;
                }

                RegisterContentId(item.Id, $"{path}.id");
                ValidateRequired(item.Act, $"{path}.act", "Narrative event act is required.");
                ValidateRequired(item.Category, $"{path}.category", "Narrative event category is required.");
                ValidateRequired(item.FactId, $"{path}.factId", "Gameplay fact identifier is required.");
                ValidateRequired(item.Message, $"{path}.message", "Narrative event message is required.");
                if (item.Message?.Contains("\\n", StringComparison.Ordinal) == true)
                    Add("narrative.event.message.newline.invalid", $"{path}.message",
                        "Narrative event messages must use actual newline characters, not escaped newline text.");
                if (!IsDeliveryScope(item.DeliveryScope))
                    Add("narrative.event.deliveryScope.invalid", $"{path}.deliveryScope",
                        "Delivery scope must be 'run' or 'permanent'.");

                if (!string.IsNullOrWhiteSpace(item.MilestoneId) && !milestoneIds.Contains(item.MilestoneId))
                    Add("narrative.milestone.unknown", $"{path}.milestoneId",
                        $"Milestone '{item.MilestoneId}' does not exist.");

                ValidateFilters(item.Filters, $"{path}.filters");

                if (item.Requirements is { } requirements)
                    ValidateConditionStructure(requirements, $"{path}.requirements");
            }
        }

        void ValidateFilters(IReadOnlyList<FactPayloadFilterDefinition?>? filters, string path)
        {
            if (filters is null)
            {
                Add("narrative.collection.required", path, "The fact filter collection is required.");
                return;
            }

            for (var index = 0; index < filters.Count; index++)
            {
                var filter = filters[index];
                var filterPath = $"{path}[{index}]";
                if (filter is null)
                {
                    Add("narrative.definition.required", filterPath, "A fact payload filter is required.");
                    continue;
                }

                ValidateRequired(filter.Field, $"{filterPath}.field", "Fact payload field is required.");
                if (!IsFilterOperator(filter.Operator))
                    Add("narrative.filter.operator.invalid", $"{filterPath}.operator",
                        "Filter operator must be equals, notEquals, greaterThan or lessThan.");
                if (filter.Value.ValueKind is System.Text.Json.JsonValueKind.Undefined or System.Text.Json.JsonValueKind.Null)
                    Add("narrative.filter.value.required", $"{filterPath}.value", "Fact filter value is required.");
            }
        }

        void ValidateDiscoveries()
        {
            if (discoveries.Discoveries is null)
            {
                Add("narrative.collection.required", "discoveries", "The discovery collection is required.");
                return;
            }

            HashSet<string> fileKeys = new(StringComparer.Ordinal);
            for (var index = 0; index < discoveries.Discoveries.Count; index++)
            {
                var item = discoveries.Discoveries[index];
                var path = $"discoveries[{index}]";
                if (item is null)
                {
                    Add("narrative.definition.required", path, "A discovery definition is required.");
                    continue;
                }

                RegisterContentId(item.Id, $"{path}.id");
                if (!string.IsNullOrWhiteSpace(item.Id))
                    discoveryIds.Add(item.Id);
                ValidateRequired(item.Hostname, $"{path}.hostname", "Discovery hostname is required.");
                ValidateRequired(item.Path, $"{path}.path", "Discovery file path is required.");
                ValidateRequired(item.Message, $"{path}.message", "Discovery message is required.");
                ValidateRequired(item.FileContent, $"{path}.fileContent", "Discovery file content is required.");

                if (!IsValidVirtualPath(item.Path))
                    Add("narrative.discovery.path.invalid", $"{path}.path",
                        "Discovery path must be a normalized, root-relative virtual file path.");

                if (!string.Equals(item.Requirement, "optional", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(item.Requirement, "required", StringComparison.OrdinalIgnoreCase))
                {
                    Add("narrative.discovery.requirement.invalid", $"{path}.requirement",
                        "Discovery requirement must be 'optional' or 'required'.");
                }

                if (!string.IsNullOrWhiteSpace(item.Hostname) && !string.IsNullOrWhiteSpace(item.Path))
                {
                    var key = item.Hostname.Trim().ToUpperInvariant() + "\0" + item.Path;
                    if (!fileKeys.Add(key))
                        Add("narrative.discovery.file.duplicate", $"{path}.path",
                            $"A discovery is already registered for '{item.Hostname}:{item.Path}'.");
                }
            }
        }

        void ValidateDialogue()
        {
            if (dialogue.Entries is null)
            {
                Add("narrative.collection.required", "entries", "The dialogue entry collection is required.");
                return;
            }

            for (var index = 0; index < dialogue.Entries.Count; index++)
            {
                var entry = dialogue.Entries[index];
                var path = $"entries[{index}]";
                if (entry is null)
                {
                    Add("narrative.definition.required", path, "A dialogue entry definition is required.");
                    continue;
                }

                RegisterContentId(entry.Id, $"{path}.id");
                if (!string.IsNullOrWhiteSpace(entry.Id))
                    dialogueEntryIds.Add(entry.Id);
                ValidateRequired(entry.Act, $"{path}.act", "Dialogue act is required.");
                ValidateRequired(entry.Category, $"{path}.category", "Dialogue category is required.");
                ValidateRequired(entry.Title, $"{path}.title", "Dialogue title is required.");
                ValidateRequired(entry.RootNodeId, $"{path}.rootNodeId", "Dialogue root node ID is required.");

                var isTopic = string.Equals(entry.Kind, "topic", StringComparison.OrdinalIgnoreCase);
                var isScene = string.Equals(entry.Kind, "scene", StringComparison.OrdinalIgnoreCase);
                if (!isTopic && !isScene)
                    Add("narrative.dialogue.kind.invalid", $"{path}.kind", "Dialogue kind must be 'topic' or 'scene'.");
                if (isScene && string.IsNullOrWhiteSpace(entry.PendingNotice))
                    Add("narrative.dialogue.notice.required", $"{path}.pendingNotice", "A Scene must define a pending notice.");
                if (isTopic && !string.IsNullOrWhiteSpace(entry.PendingNotice))
                    Add("narrative.dialogue.notice.notAllowed", $"{path}.pendingNotice", "A Topic cannot define a pending notice.");

                if (entry.Requirements is { } requirements)
                    ValidateConditionStructure(requirements, $"{path}.requirements");

                ValidateDialogueNodes(entry, path);
            }
        }

        void ValidateDialogueNodes(DialogueEntryDefinition entry, string entryPath)
        {
            var nodes = entry.Nodes;
            if (nodes is null || nodes.Count == 0)
            {
                Add("narrative.dialogue.nodes.required", $"{entryPath}.nodes", "A dialogue entry must define at least one node.");
                return;
            }

            Dictionary<string, DialogueNodeDefinition> nodesById = new(StringComparer.Ordinal);
            HashSet<string> replyIds = new(StringComparer.Ordinal);
            HashSet<string> additionIds = new(StringComparer.Ordinal);

            for (var nodeIndex = 0; nodeIndex < nodes.Count; nodeIndex++)
            {
                var node = nodes[nodeIndex];
                var nodePath = $"{entryPath}.nodes[{nodeIndex}]";
                if (node is null)
                {
                    Add("narrative.definition.required", nodePath, "A dialogue node definition is required.");
                    continue;
                }

                if (string.IsNullOrWhiteSpace(node.Id))
                    Add("narrative.dialogue.node.id.required", $"{nodePath}.id", "Dialogue node ID is required.");
                else if (!nodesById.TryAdd(node.Id, node))
                    Add("narrative.dialogue.node.id.duplicate", $"{nodePath}.id", $"Node ID '{node.Id}' is duplicated in this entry.");

                ValidateRequired(node.Text, $"{nodePath}.text", "Dialogue node text is required.");

                if (node.Replies is null)
                {
                    Add("narrative.collection.required", $"{nodePath}.replies", "The reply collection is required.");
                }
                else
                {
                    for (var replyIndex = 0; replyIndex < node.Replies.Count; replyIndex++)
                    {
                        var reply = node.Replies[replyIndex];
                        var replyPath = $"{nodePath}.replies[{replyIndex}]";
                        if (reply is null)
                        {
                            Add("narrative.definition.required", replyPath, "A dialogue reply definition is required.");
                            continue;
                        }

                        ValidateRequired(reply.Id, $"{replyPath}.id", "Dialogue reply ID is required.");
                        if (!string.IsNullOrWhiteSpace(reply.Id) && !replyIds.Add(reply.Id))
                            Add("narrative.dialogue.reply.id.duplicate", $"{replyPath}.id",
                                $"Reply ID '{reply.Id}' is duplicated in this entry.");
                        ValidateRequired(reply.Text, $"{replyPath}.text", "Dialogue reply text is required.");
                    }
                }

                if (node.Additions is null)
                {
                    Add("narrative.collection.required", $"{nodePath}.additions", "The addition collection is required.");
                }
                else
                {
                    for (var additionIndex = 0; additionIndex < node.Additions.Count; additionIndex++)
                    {
                        var addition = node.Additions[additionIndex];
                        var additionPath = $"{nodePath}.additions[{additionIndex}]";
                        if (addition is null)
                        {
                            Add("narrative.definition.required", additionPath, "A dialogue addition definition is required.");
                            continue;
                        }

                        ValidateRequired(addition.Id, $"{additionPath}.id", "Dialogue addition ID is required.");
                        if (!string.IsNullOrWhiteSpace(addition.Id) && !additionIds.Add(addition.Id))
                            Add("narrative.dialogue.addition.id.duplicate", $"{additionPath}.id",
                                $"Addition ID '{addition.Id}' is duplicated in this entry.");
                        ValidateRequired(addition.Text, $"{additionPath}.text", "Dialogue addition text is required.");
                        if (addition.Condition is null)
                            Add("narrative.dialogue.addition.condition.required", $"{additionPath}.condition",
                                "A dialogue addition condition is required.");
                        else
                            ValidateConditionStructure(addition.Condition, $"{additionPath}.condition");
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(entry.RootNodeId) || !nodesById.ContainsKey(entry.RootNodeId))
                Add("narrative.dialogue.root.unknown", $"{entryPath}.rootNodeId",
                    $"Root node '{entry.RootNodeId}' does not exist.");

            foreach (var (nodeIndex, node) in nodes.Select((node, index) => (index, node)))
            {
                if (node?.Replies is null)
                    continue;

                for (var replyIndex = 0; replyIndex < node.Replies.Count; replyIndex++)
                {
                    var reply = node.Replies[replyIndex];
                    if (reply is null || string.IsNullOrWhiteSpace(reply.NextNodeId))
                        continue;
                    if (!nodesById.ContainsKey(reply.NextNodeId))
                        Add("narrative.dialogue.reply.target.unknown",
                            $"{entryPath}.nodes[{nodeIndex}].replies[{replyIndex}].nextNodeId",
                            $"Target node '{reply.NextNodeId}' does not exist.");
                }
            }

            if (!string.IsNullOrWhiteSpace(entry.RootNodeId) && nodesById.ContainsKey(entry.RootNodeId))
            {
                HashSet<string> reachable = new(StringComparer.Ordinal);
                Queue<string> pending = new();
                pending.Enqueue(entry.RootNodeId);
                while (pending.TryDequeue(out var currentId))
                {
                    if (!reachable.Add(currentId) || !nodesById.TryGetValue(currentId, out var current))
                        continue;
                    foreach (var next in current.Replies?.Where(reply => reply is not null)
                                 .Select(reply => reply!.NextNodeId)
                                 .Where(next => !string.IsNullOrWhiteSpace(next)) ?? [])
                    {
                        if (next is not null && nodesById.ContainsKey(next))
                            pending.Enqueue(next);
                    }
                }

                foreach (var nodeId in nodesById.Keys.Where(id => !reachable.Contains(id)))
                    Add("narrative.dialogue.node.unreachable", $"{entryPath}.nodes",
                        $"Dialogue node '{nodeId}' cannot be reached from the root.");
            }

            if (!string.IsNullOrWhiteSpace(entry.Id))
                replyIdsByEntry[entry.Id] = replyIds;
        }

        void ValidateDialogueConditionReferences()
        {
            if (events.Events is not null)
            {
                for (var eventIndex = 0; eventIndex < events.Events.Count; eventIndex++)
                {
                    if (events.Events[eventIndex]?.Requirements is { } eventRequirements)
                        ValidateConditionReferences(eventRequirements, $"events[{eventIndex}].requirements");
                }
            }

            if (dialogue.Entries is null)
                return;

            for (var entryIndex = 0; entryIndex < dialogue.Entries.Count; entryIndex++)
            {
                var entry = dialogue.Entries[entryIndex];
                if (entry is null)
                    continue;

                if (entry.Requirements is { } requirements)
                    ValidateConditionReferences(requirements, $"entries[{entryIndex}].requirements");

                if (entry.Nodes is null)
                    continue;
                for (var nodeIndex = 0; nodeIndex < entry.Nodes.Count; nodeIndex++)
                {
                    var node = entry.Nodes[nodeIndex];
                    if (node?.Additions is null)
                        continue;
                    for (var additionIndex = 0; additionIndex < node.Additions.Count; additionIndex++)
                    {
                        var addition = node.Additions[additionIndex];
                        if (addition?.Condition is { } condition)
                            ValidateConditionReferences(condition,
                                $"entries[{entryIndex}].nodes[{nodeIndex}].additions[{additionIndex}].condition");
                    }
                }
            }
        }

        void ValidateConditionStructure(ConditionDefinition condition, string path)
        {
            foreach (var error in conditionValidator.Validate(condition))
                Add(error.Code, CombinePath(path, error.Path), error.Message);
        }

        void ValidateConditionReferences(ConditionDefinition condition, string path, int depth = 0)
        {
            if (depth > ConditionDefinitionValidator.MaximumNestingDepth)
                return;

            switch (condition)
            {
                case CapabilityAvailableConditionDefinition capability:
                    if (!capabilityIds.Contains(capability.CapabilityId))
                        Add("narrative.capability.unknown", $"{path}.capabilityId",
                            $"Capability '{capability.CapabilityId}' does not exist.");
                    break;

                case MilestoneCompletedConditionDefinition milestone:
                    if (!milestoneIds.Contains(milestone.MilestoneId))
                        Add("narrative.milestone.unknown", $"{path}.milestoneId",
                            $"Milestone '{milestone.MilestoneId}' does not exist.");
                    break;

                case ProgramOwnedConditionDefinition program:
                    if (!programIds.Contains(program.ProgramId))
                        Add("narrative.program.unknown", $"{path}.programId",
                            $"Program '{program.ProgramId}' does not exist.");
                    break;

                case DiscoveryReadConditionDefinition discovery:
                    if (!discoveryIds.Contains(discovery.DiscoveryId))
                        Add("narrative.discovery.unknown", $"{path}.discoveryId",
                            $"Discovery '{discovery.DiscoveryId}' does not exist.");
                    break;

                case DialogueEntryCompletedConditionDefinition entry:
                    if (!dialogueEntryIds.Contains(entry.EntryId))
                        Add("narrative.dialogue.entry.unknown", $"{path}.entryId",
                            $"Dialogue entry '{entry.EntryId}' does not exist.");
                    break;

                case DialogueChoiceRecordedConditionDefinition choice:
                    if (!dialogueEntryIds.Contains(choice.EntryId))
                    {
                        Add("narrative.dialogue.entry.unknown", $"{path}.entryId",
                            $"Dialogue entry '{choice.EntryId}' does not exist.");
                    }
                    else if (!replyIdsByEntry.TryGetValue(choice.EntryId, out var replies) || !replies.Contains(choice.ReplyId))
                    {
                        Add("narrative.dialogue.reply.unknown", $"{path}.replyId",
                            $"Reply '{choice.ReplyId}' does not exist in dialogue entry '{choice.EntryId}'.");
                    }
                    break;

                case AllOfConditionDefinition { Conditions: { } all }:
                    for (var index = 0; index < all.Count; index++)
                    {
                        if (all[index] is { } child)
                            ValidateConditionReferences(child, $"{path}.conditions[{index}]", depth + 1);
                    }
                    break;

                case AnyOfConditionDefinition { Conditions: { } any }:
                    for (var index = 0; index < any.Count; index++)
                    {
                        if (any[index] is { } child)
                            ValidateConditionReferences(child, $"{path}.conditions[{index}]", depth + 1);
                    }
                    break;

                case NotConditionDefinition { Condition: { } child }:
                    ValidateConditionReferences(child, $"{path}.condition", depth + 1);
                    break;
            }
        }

        void RegisterContentId(string? id, string path)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                Add("narrative.id.required", path, "Content identifier is required.");
                return;
            }

            if (!allContentIds.Add(id))
                Add("narrative.id.duplicate", path, $"Content ID '{id}' is already used by another definition.");
        }

        void ValidateRequired(string? value, string path, string message)
        {
            if (string.IsNullOrWhiteSpace(value))
                Add("narrative.value.required", path, message);
        }

        void Add(string code, string path, string message) =>
            errors.Add(new NarrativeContentValidationError(code, path, message));
    }

    private static HashSet<string> CollectIds<T>(
        IReadOnlyList<T?>? definitions,
        Func<T, string> getId) where T : class
    {
        HashSet<string> ids = new(StringComparer.Ordinal);
        if (definitions is null)
            return ids;

        foreach (var definition in definitions)
        {
            if (definition is null)
                continue;
            var id = getId(definition);
            if (!string.IsNullOrWhiteSpace(id))
                ids.Add(id);
        }

        return ids;
    }

    private static bool IsDeliveryScope(string? value) =>
        value is not null &&
        (value.Equals("run", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("permanent", StringComparison.OrdinalIgnoreCase));

    private static bool IsFilterOperator(string? value) =>
        value is not null &&
        (value.Equals("equals", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("notEquals", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("greaterThan", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("lessThan", StringComparison.OrdinalIgnoreCase) ||
         value.Equals("contains", StringComparison.OrdinalIgnoreCase));

    private static bool IsValidVirtualPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith('/') || path.Contains('\\'))
            return false;

        var segments = path.Split('/');
        return segments.All(segment =>
            segment.Length > 0 &&
            segment is not "." and not ".." &&
            !segment.Any(char.IsControl));
    }

    private static string CombinePath(string root, string child) =>
        child == "$" ? root : root + child[1..];
}
