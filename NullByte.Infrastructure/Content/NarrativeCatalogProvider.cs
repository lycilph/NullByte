using NullByte.Content.Conditions;
using NullByte.Content.Facts;
using NullByte.Content.Narrative;
using NullByte.Content.Progression;
using NullByte.Core.Gameplay;
using NullByte.Core.Conditions;
using NullByte.Core.Facts;
using NullByte.Core.Narrative;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads, validates and maps authored narrative content into Core runtime models.</summary>
public sealed class NarrativeCatalogProvider : INarrativeCatalogProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly Regex PlaceholderPattern = new(
        @"\{(?<field>[A-Za-z][A-Za-z0-9_]*)\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly ContentManifestProvider manifestProvider;
    private readonly IGameFactVocabulary factVocabulary;

    public NarrativeCatalogProvider()
        : this(new ContentManifestProvider(), new GameFactVocabulary())
    {
    }

    public NarrativeCatalogProvider(ContentManifestProvider manifestProvider)
        : this(manifestProvider, new GameFactVocabulary())
    {
    }

    public NarrativeCatalogProvider(
        ContentManifestProvider manifestProvider,
        IGameFactVocabulary factVocabulary)
    {
        ArgumentNullException.ThrowIfNull(manifestProvider);
        ArgumentNullException.ThrowIfNull(factVocabulary);
        this.manifestProvider = manifestProvider;
        this.factVocabulary = factVocabulary;
    }

    public NarrativeCatalog Load()
    {
        var events = LoadFile<NarrativeEventContentDefinition>("narrativeEvents");
        var discoveries = LoadFile<DiscoveryContentDefinition>("discoveries");
        var dialogue = LoadFile<DialogueContentDefinition>("dialogue");
        var progression = LoadFile<ProgressionContentDefinition>("progression");

        var errors = new NarrativeContentValidator()
            .Validate(events, discoveries, dialogue, progression)
            .ToList();

        errors.AddRange(new ProgressionContentValidator()
            .Validate(progression)
            .Select(error => new NarrativeContentValidationError(error.Code, error.Path, error.Message)));

        ValidateFactBindings(events, errors);

        if (errors.Count > 0)
        {
            var details = string.Join(
                Environment.NewLine,
                errors.Select(error => $"{error.Path}: {error.Message}"));
            throw new InvalidDataException($"The authored narrative content is invalid:{Environment.NewLine}{details}");
        }

        return new NarrativeCatalog(
            events.Events!.Select(item => MapEvent(item!)).ToImmutableArray(),
            discoveries.Discoveries!.Select(item => MapDiscovery(item!)).ToImmutableArray(),
            dialogue.Entries!.Select(item => MapDialogueEntry(item!)).ToImmutableArray());
    }

    private T LoadFile<T>(string manifestKey) where T : class
    {
        var path = manifestProvider.GetContentFilePath(manifestKey);
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<T>(json, JsonOptions)
            ?? throw new InvalidDataException($"The authored '{manifestKey}' content file '{path}' is empty.");
    }

    private void ValidateFactBindings(
        NarrativeEventContentDefinition content,
        ICollection<NarrativeContentValidationError> errors)
    {
        if (content.Events is null)
            return;

        for (var eventIndex = 0; eventIndex < content.Events.Count; eventIndex++)
        {
            var item = content.Events[eventIndex];
            if (item is null || !factVocabulary.IsKnown(item.FactId))
            {
                if (item is not null)
                    errors.Add(new NarrativeContentValidationError(
                        "narrative.fact.unknown",
                        $"events[{eventIndex}].factId",
                        $"Gameplay fact '{item.FactId}' is not registered in the code-owned fact vocabulary."));
                continue;
            }

            var fields = factVocabulary.GetPayloadFields(item.FactId);
            foreach (Match match in PlaceholderPattern.Matches(item.Message))
            {
                var field = match.Groups["field"].Value;
                if (!fields.ContainsKey(field))
                {
                    errors.Add(new NarrativeContentValidationError(
                        "narrative.placeholder.unknown",
                        $"events[{eventIndex}].message",
                        $"Placeholder '{{{field}}}' is not a field of fact '{item.FactId}'."));
                }
            }

            if (item.Filters is null)
                continue;

            for (var filterIndex = 0; filterIndex < item.Filters.Count; filterIndex++)
            {
                var filter = item.Filters[filterIndex];
                if (filter is null)
                    continue;

                if (string.IsNullOrWhiteSpace(filter.Field) || !fields.TryGetValue(filter.Field, out var fieldType))
                {
                    errors.Add(new NarrativeContentValidationError(
                        "narrative.filter.field.unknown",
                        $"events[{eventIndex}].filters[{filterIndex}].field",
                        $"Filter field '{filter.Field}' is not declared by fact '{item.FactId}'."));
                    continue;
                }

                if (!IsCompatibleFilter(filter, fieldType))
                {
                    errors.Add(new NarrativeContentValidationError(
                        "narrative.filter.value.invalid",
                        $"events[{eventIndex}].filters[{filterIndex}].value",
                        $"Filter value or operator is incompatible with fact field '{filter.Field}' ({fieldType})."));
                }
            }
        }
    }

    private static bool IsCompatibleFilter(FactPayloadFilterDefinition filter, string fieldType)
    {
        var value = filter.Value;
        var operation = filter.Operator;
        if (fieldType == "array")
            return false;

        if (fieldType == "stringArray")
            return string.Equals(operation, "contains", StringComparison.OrdinalIgnoreCase) &&
                   value.ValueKind == JsonValueKind.String;

        if (string.Equals(operation, "contains", StringComparison.OrdinalIgnoreCase))
            return false;

        if (string.Equals(operation, "greaterThan", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(operation, "lessThan", StringComparison.OrdinalIgnoreCase))
        {
            return fieldType is "integer" or "decimal" or "number" &&
                   value.ValueKind == JsonValueKind.Number &&
                   (fieldType switch
                   {
                       "integer" => value.TryGetInt64(out _),
                       "decimal" => value.TryGetDecimal(out _),
                       _ => value.TryGetDouble(out _)
                   });
        }

        return fieldType switch
        {
            "string" or "nullableString" => value.ValueKind == JsonValueKind.String,
            "guid" => value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out _),
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
            "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
            "decimal" => value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out _),
            "number" => value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out _),
            _ => false
        };
    }

    private static NarrativeEvent MapEvent(NarrativeEventDefinition definition) =>
        new(
            definition.Id,
            definition.Act,
            definition.Category,
            definition.FactId,
            definition.MilestoneId,
            definition.Message,
            Enum.Parse<NarrativeDeliveryScope>(definition.DeliveryScope, ignoreCase: true),
            definition.Filters!.Select(filter => new FactPayloadFilter(
                filter!.Field,
                Enum.Parse<FactPayloadFilterOperator>(filter.Operator, ignoreCase: true),
                filter.Value.Clone())).ToImmutableArray(),
            definition.Requirements is null ? null : MapCondition(definition.Requirements));

    private static NarrativeDiscovery MapDiscovery(DiscoveryDefinition definition) =>
        new(
            definition.Id,
            definition.Hostname,
            definition.Path,
            definition.Requirement.Equals("required", StringComparison.OrdinalIgnoreCase),
            definition.Message,
            definition.FileContent);

    private static DialogueEntry MapDialogueEntry(DialogueEntryDefinition definition) =>
        new(
            definition.Id,
            Enum.Parse<DialogueEntryKind>(definition.Kind, ignoreCase: true),
            definition.Act,
            definition.Category,
            definition.Title,
            definition.RootNodeId,
            definition.PendingNotice,
            definition.Requirements is null ? null : MapCondition(definition.Requirements),
            definition.Nodes!.Select(item => MapDialogueNode(item!)).ToImmutableArray());

    private static DialogueNode MapDialogueNode(DialogueNodeDefinition definition) =>
        new(
            definition.Id,
            definition.Text,
            definition.Replies!.Select(reply => new DialogueReply(
                reply!.Id,
                reply.Text,
                reply.NextNodeId)).ToImmutableArray(),
            definition.Additions!.Select(addition => new DialogueAddition(
                addition!.Id,
                addition.Text,
                MapCondition(addition.Condition!))).ToImmutableArray());

    private static GameCondition MapCondition(ConditionDefinition condition) =>
        condition switch
        {
            AllOfConditionDefinition allOf =>
                new AllOfGameCondition(allOf.Conditions!.Select(child => MapCondition(child!)).ToImmutableArray()),
            AnyOfConditionDefinition anyOf =>
                new AnyOfGameCondition(anyOf.Conditions!.Select(child => MapCondition(child!)).ToImmutableArray()),
            NotConditionDefinition not =>
                new NotGameCondition(MapCondition(not.Condition!)),
            CapabilityAvailableConditionDefinition capability =>
                new CapabilityAvailableGameCondition(capability.CapabilityId),
            MilestoneCompletedConditionDefinition milestone =>
                new MilestoneCompletedGameCondition(milestone.MilestoneId),
            ProgramOwnedConditionDefinition program =>
                new ProgramOwnedGameCondition(program.ProgramId),
            DiscoveryReadConditionDefinition discovery =>
                new DiscoveryReadGameCondition(discovery.DiscoveryId),
            DialogueEntryCompletedConditionDefinition entry =>
                new DialogueEntryCompletedGameCondition(entry.EntryId),
            DialogueChoiceRecordedConditionDefinition choice =>
                new DialogueChoiceRecordedGameCondition(choice.EntryId, choice.ReplyId),
            _ => throw new InvalidDataException($"Unsupported condition type '{condition.GetType().Name}'.")
        };
}
