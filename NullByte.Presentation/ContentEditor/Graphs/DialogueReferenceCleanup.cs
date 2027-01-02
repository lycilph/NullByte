using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Graphs;

internal sealed class DialogueCleanupPlan
{
    private readonly IReadOnlyList<Action> actions;

    public DialogueCleanupPlan(IReadOnlyList<string> descriptions, IReadOnlyList<Action> actions)
    {
        Descriptions = descriptions;
        this.actions = actions;
    }

    public IReadOnlyList<string> Descriptions { get; }

    public void Apply()
    {
        foreach (var action in actions)
            action();
    }
}

internal static class DialogueReferenceCleanup
{
    public static DialogueCleanupPlan PlanEntryRemoval(
        ContentPackWorkspace workspace,
        string entryId,
        ContentJsonObject? skipEntry)
    {
        ArgNull(workspace);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryId);
        bool Predicate(string type, string? referencedEntryId, string? replyId) =>
            (string.Equals(type, "dialogueEntryCompleted", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(type, "dialogueChoiceRecorded", StringComparison.OrdinalIgnoreCase)) &&
            string.Equals(referencedEntryId, entryId, StringComparison.Ordinal);
        var descriptions = new List<string>();
        var actions = new List<Action>();
        CollectConditionSites(workspace, Predicate, skipEntry, descriptions, actions);
        CollectRuleEffects(workspace, entryId, descriptions, actions);
        return new DialogueCleanupPlan(descriptions, actions);
    }

    public static DialogueCleanupPlan PlanReplyRemoval(
        ContentPackWorkspace workspace,
        string entryId,
        IReadOnlyCollection<string> replyIds)
    {
        ArgNull(workspace);
        ArgumentException.ThrowIfNullOrWhiteSpace(entryId);
        ArgumentNullException.ThrowIfNull(replyIds);
        var removeIds = new HashSet<string>(replyIds, StringComparer.OrdinalIgnoreCase);
        bool Predicate(string type, string? referencedEntryId, string? replyId) =>
            string.Equals(type, "dialogueChoiceRecorded", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(referencedEntryId, entryId, StringComparison.Ordinal) &&
            !string.IsNullOrWhiteSpace(replyId) &&
            removeIds.Contains(replyId);
        var descriptions = new List<string>();
        var actions = new List<Action>();
        CollectConditionSites(workspace, Predicate, null, descriptions, actions);
        return new DialogueCleanupPlan(descriptions, actions);
    }

    public static bool TryRemoveRequirementCondition(
        ContentPackWorkspace workspace,
        string conditionLeafPath,
        out Action? apply)
    {
        ArgNull(workspace);
        ArgumentException.ThrowIfNullOrWhiteSpace(conditionLeafPath);
        apply = null;
        var tokens = ParseTokens(conditionLeafPath);
        if (tokens.Length < 3 ||
            tokens[2] != "requirements" ||
            (tokens[0] != "dialogues" && tokens[0] != "rules") ||
            !int.TryParse(tokens[1], out var ownerIndex))
        {
            return false;
        }
        var section = tokens[0] == "dialogues" ? DialogueGraphProjector.Section : "eventRules";
        var array = ContentGraphJson.Array(ContentGraphJson.Root(workspace, section), tokens[0]);
        if (array is null || ownerIndex < 0 || ownerIndex >= array.Items.Count ||
            array.Items[ownerIndex].Value is not ContentJsonObject owner ||
            owner.Get("requirements") is not ContentJsonObject condition)
        {
            return false;
        }
        var remaining = tokens[3..];
        apply = () =>
        {
            if (RemoveConditionAtPath(condition, remaining, 0))
                owner.Remove("requirements");
        };
        return true;
    }

    public static bool TryRemoveAdditionCondition(
        ContentPackWorkspace workspace,
        string conditionLeafPath,
        out string? description,
        out Action? apply)
    {
        ArgNull(workspace);
        ArgumentException.ThrowIfNullOrWhiteSpace(conditionLeafPath);
        description = null;
        apply = null;
        var tokens = ParseTokens(conditionLeafPath);
        if (tokens.Length < 6 ||
            tokens[0] != "dialogues" ||
            tokens[2] != "nodes" ||
            tokens[4] != "additions" ||
            !int.TryParse(tokens[1], out var entryIndex) ||
            !int.TryParse(tokens[3], out var nodeIndex) ||
            !int.TryParse(tokens[5], out var additionIndex))
        {
            return false;
        }
        var dialogues = ContentGraphJson.Array(
            ContentGraphJson.Root(workspace, DialogueGraphProjector.Section),
            "dialogues");
        if (dialogues is null || entryIndex < 0 || entryIndex >= dialogues.Items.Count ||
            dialogues.Items[entryIndex].Value is not ContentJsonObject entry ||
            entry.Get("nodes") is not ContentJsonArray nodes ||
            nodeIndex < 0 || nodeIndex >= nodes.Items.Count ||
            nodes.Items[nodeIndex].Value is not ContentJsonObject node ||
            node.Get("additions") is not ContentJsonArray additions ||
            additionIndex < 0 || additionIndex >= additions.Items.Count ||
            additions.Items[additionIndex].Value is not ContentJsonObject addition)
        {
            return false;
        }
        var entryId = ContentGraphJson.String(entry, "id") ?? $"#{entryIndex}";
        var nodeId = ContentGraphJson.String(node, "id") ?? $"#{nodeIndex}";
        var additionId = ContentGraphJson.String(addition, "id") ?? $"#{additionIndex}";
        description = $"Addition '{additionId}' on node '{nodeId}' in dialogue '{entryId}'";
        apply = () => ContentGraphJson.RemoveReference(additions, addition);
        return true;
    }

    private static void CollectConditionSites(
        ContentPackWorkspace workspace,
        Func<string, string?, string?, bool> predicate,
        ContentJsonObject? skipEntry,
        List<string> descriptions,
        List<Action> actions)
    {
        var dialogues = ContentGraphJson.Array(
            ContentGraphJson.Root(workspace, DialogueGraphProjector.Section),
            "dialogues");
        if (dialogues is not null)
        {
            foreach (var entryItem in dialogues.Items)
            {
                if (entryItem.Value is not ContentJsonObject entry || ReferenceEquals(entry, skipEntry))
                    continue;
                var entryId = ContentGraphJson.String(entry, "id") ?? "(no id)";
                CollectRequirement(
                    entry,
                    $"Requirement in dialogue '{entryId}'",
                    predicate,
                    descriptions,
                    actions);
                if (entry.Get("nodes") is not ContentJsonArray nodes)
                    continue;
                foreach (var nodeItem in nodes.Items)
                {
                    if (nodeItem.Value is not ContentJsonObject node ||
                        node.Get("additions") is not ContentJsonArray additions)
                    {
                        continue;
                    }
                    foreach (var additionItem in additions.Items)
                    {
                        if (additionItem.Value is not ContentJsonObject addition ||
                            addition.Get("condition") is not ContentJsonObject condition ||
                            !ConditionContainsMatch(condition, predicate))
                        {
                            continue;
                        }
                        var additionId = ContentGraphJson.String(addition, "id") ?? "(addition)";
                        descriptions.Add($"Addition '{additionId}' in dialogue '{entryId}'");
                        actions.Add(() => ContentGraphJson.RemoveReference(additions, addition));
                    }
                }
            }
        }

        var rules = ContentGraphJson.Array(ContentGraphJson.Root(workspace, "eventRules"), "rules");
        if (rules is null)
            return;
        foreach (var ruleItem in rules.Items)
        {
            if (ruleItem.Value is not ContentJsonObject rule)
                continue;
            var ruleId = ContentGraphJson.String(rule, "id") ?? "(no id)";
            CollectRequirement(
                rule,
                $"Requirement in rule '{ruleId}'",
                predicate,
                descriptions,
                actions);
        }
    }

    private static void CollectRuleEffects(
        ContentPackWorkspace workspace,
        string entryId,
        List<string> descriptions,
        List<Action> actions)
    {
        var rules = ContentGraphJson.Array(ContentGraphJson.Root(workspace, "eventRules"), "rules");
        if (rules is null)
            return;
        foreach (var ruleItem in rules.Items)
        {
            if (ruleItem.Value is not ContentJsonObject rule ||
                rule.Get("effects") is not ContentJsonArray effects)
            {
                continue;
            }
            var ruleId = ContentGraphJson.String(rule, "id") ?? "(no id)";
            foreach (var effectItem in effects.Items)
            {
                if (effectItem.Value is not ContentJsonObject effect)
                    continue;
                if (!string.Equals(ContentGraphJson.String(effect, "type"), "queueDialogueScene", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.Equals(ContentGraphJson.String(effect, "entryId"), entryId, StringComparison.Ordinal))
                    continue;
                descriptions.Add($"Effect 'queueDialogueScene' in rule '{ruleId}'");
                actions.Add(() => ContentGraphJson.RemoveReference(effects, effect));
            }
        }
    }

    private static void CollectRequirement(
        ContentJsonObject owner,
        string description,
        Func<string, string?, string?, bool> predicate,
        List<string> descriptions,
        List<Action> actions)
    {
        if (owner.Get("requirements") is not ContentJsonObject condition ||
            !ConditionContainsMatch(condition, predicate))
        {
            return;
        }
        descriptions.Add(description);
        actions.Add(() =>
        {
            if (RemoveMatchingLeaves(condition, predicate))
                owner.Remove("requirements");
        });
    }

    private static bool ConditionContainsMatch(
        ContentJsonObject condition,
        Func<string, string?, string?, bool> predicate)
    {
        var type = ContentGraphJson.String(condition, "type") ?? string.Empty;
        if (string.Equals(type, "allOf", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(type, "anyOf", StringComparison.OrdinalIgnoreCase))
        {
            if (condition.Get("conditions") is not ContentJsonArray conditions)
                return false;
            foreach (var item in conditions.Items)
            {
                if (item.Value is ContentJsonObject child && ConditionContainsMatch(child, predicate))
                    return true;
            }
            return false;
        }
        if (string.Equals(type, "not", StringComparison.OrdinalIgnoreCase) &&
            condition.Get("condition") is ContentJsonObject inner)
        {
            return ConditionContainsMatch(inner, predicate);
        }
        return predicate(
            type,
            ContentGraphJson.String(condition, "entryId"),
            ContentGraphJson.String(condition, "replyId"));
    }

    private static bool RemoveMatchingLeaves(
        ContentJsonObject condition,
        Func<string, string?, string?, bool> predicate)
    {
        var type = ContentGraphJson.String(condition, "type") ?? string.Empty;
        if (string.Equals(type, "allOf", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(type, "anyOf", StringComparison.OrdinalIgnoreCase))
        {
            if (condition.Get("conditions") is not ContentJsonArray conditions)
                return false;
            var removedAny = false;
            for (var index = conditions.Items.Count - 1; index >= 0; index--)
            {
                if (conditions.Items[index].Value is ContentJsonObject child &&
                    RemoveMatchingLeaves(child, predicate))
                {
                    conditions.RemoveAt(index);
                    removedAny = true;
                }
            }
            return removedAny && conditions.Items.Count == 0;
        }
        if (string.Equals(type, "not", StringComparison.OrdinalIgnoreCase) &&
            condition.Get("condition") is ContentJsonObject inner)
        {
            if (!RemoveMatchingLeaves(inner, predicate))
                return false;
            condition.Remove("condition");
            return true;
        }
        return predicate(
            type,
            ContentGraphJson.String(condition, "entryId"),
            ContentGraphJson.String(condition, "replyId"));
    }

    private static bool RemoveConditionAtPath(ContentJsonObject condition, string[] tokens, int index)
    {
        if (index >= tokens.Length)
            return true;
        var token = tokens[index];
        if (token == "conditions" &&
            condition.Get("conditions") is ContentJsonArray conditions &&
            index + 1 < tokens.Length &&
            int.TryParse(tokens[index + 1], out var childIndex) &&
            childIndex >= 0 &&
            childIndex < conditions.Items.Count &&
            conditions.Items[childIndex].Value is ContentJsonObject child)
        {
            var removed = RemoveConditionAtPath(child, tokens, index + 2);
            if (removed)
                conditions.RemoveAt(childIndex);
            return removed && conditions.Items.Count == 0;
        }
        if (token == "condition" &&
            condition.Get("condition") is ContentJsonObject inner)
        {
            var removed = RemoveConditionAtPath(inner, tokens, index + 1);
            if (removed)
                condition.Remove("condition");
            return removed;
        }
        return false;
    }

    internal static string[] ParseTokens(string jsonPath)
    {
        if (string.IsNullOrEmpty(jsonPath) || jsonPath[0] != '/')
            return [];
        return jsonPath[1..]
            .Split('/')
            .Select(token => token
                .Replace("~1", "/", StringComparison.Ordinal)
                .Replace("~0", "~", StringComparison.Ordinal))
            .ToArray();
    }

    private static void ArgNull(ContentPackWorkspace workspace) =>
        ArgumentNullException.ThrowIfNull(workspace);
}
