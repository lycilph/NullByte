using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.EventRules;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public enum RuleFilterOperator
{
    Equals,
    NotEquals,
    In,
    GreaterThan,
    GreaterThanOrEqual,
    LessThan,
    LessThanOrEqual
}

public enum RuleStringComparison
{
    Ordinal,
    OrdinalIgnoreCase
}

public abstract record RuleFilterValue;

public sealed record RuleBooleanFilterValue(bool Value) : RuleFilterValue;

public sealed record RuleNumberFilterValue(decimal Value) : RuleFilterValue;

public sealed record RuleStringFilterValue(string Value) : RuleFilterValue;

public sealed record EventFilterDefinition(
    string Property,
    RuleFilterOperator Operator,
    RuleFilterValue? Value,
    ImmutableArray<RuleFilterValue> Values = default,
    RuleStringComparison? Comparison = null);

public sealed record EventTriggerDefinition(
    string Event,
    ImmutableArray<EventFilterDefinition> Filters = default);

public sealed record EventRuleDefinition(
    string Id,
    bool Milestone,
    ImmutableArray<EventTriggerDefinition> Triggers,
    NarrativeCondition? Requirements,
    ImmutableArray<RuleEffect> Effects,
    Lifetime Lifetime,
    bool Repeatable = false,
    bool TutorialOnly = false);
