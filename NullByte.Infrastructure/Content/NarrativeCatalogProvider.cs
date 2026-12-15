using NullByte.Content.Conditions;
using NullByte.Content.Narrative;
using NullByte.Content.Progression;
using NullByte.Core.Gameplay;
using NullByte.Core.Conditions;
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
        var images = LoadFile<ImageCatalogContentDefinition>("images");
        var progression = LoadFile<ProgressionContentDefinition>("progression");

        var errors = new NarrativeContentValidator()
            .Validate(events, discoveries, dialogue, progression)
            .ToList();

        errors.AddRange(new ProgressionContentValidator()
            .Validate(progression)
            .Select(error => new NarrativeContentValidationError(error.Code, error.Path, error.Message)));

        errors.AddRange(new ImageCatalogValidator().Validate(images));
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
            dialogue.Entries!.Select(item => MapDialogueEntry(item!)).ToImmutableArray())
        {
            Images = images.Images!.Select(item => new NarrativeImage(item!.Id, item.Source, item.AltText)).ToImmutableArray()
        };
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

            foreach (var error in FactPayloadFilterValidator.Validate(
                         item.FactId,
                         item.Filters,
                         $"events[{eventIndex}].filters",
                         factVocabulary,
                         "narrative"))
            {
                errors.Add(new NarrativeContentValidationError(error.Code, error.Path, error.Message));
            }
        }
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
            definition.Requirements is null ? null : ConditionDefinitionMapper.Map(definition.Requirements));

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
            definition.Requirements is null ? null : ConditionDefinitionMapper.Map(definition.Requirements),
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
                ConditionDefinitionMapper.Map(addition.Condition!))).ToImmutableArray());


}
