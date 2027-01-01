using System.Collections.Immutable;

namespace NullByte.Core.Content;

public enum RuleFieldType
{
    Boolean,
    String,
    Integer,
    Number,
    Condition,
    ConditionList,
    ContentReference
}

public enum ContentReferenceKind
{
    None,
    Unlock,
    NarrativeEntry,
    Discovery,
    DialogueEntry,
    Program,
    Milestone
}

public enum ConditionContext
{
    Dialogue,
    Rule
}

public sealed record RuleFieldDefinition(
    string Name,
    string DisplayName,
    string Description,
    RuleFieldType Type,
    bool Required,
    ContentReferenceKind ReferenceKind = ContentReferenceKind.None,
    ImmutableArray<string> AllowedValues = default);

public sealed record EventPropertyDefinition(
    string Name,
    string DisplayName,
    string Description,
    RuleFieldType Type,
    ImmutableArray<RuleFilterOperator> Operators,
    bool IsRequired,
    bool AllowsStringComparison,
    RuleStringComparison DefaultStringComparison,
    ImmutableArray<string> AllowedValues = default);

public sealed record EventTypeDefinition(
    string Id,
    string DisplayName,
    string Description,
    ImmutableArray<EventPropertyDefinition> Properties);

public sealed record EffectTypeDefinition(
    string Id,
    string DisplayName,
    string Description,
    ImmutableArray<RuleFieldDefinition> Properties);

public sealed record ConditionTypeDefinition(
    string Id,
    string DisplayName,
    string Description,
    ImmutableArray<ConditionContext> Contexts,
    ImmutableArray<RuleFieldDefinition> Properties);
