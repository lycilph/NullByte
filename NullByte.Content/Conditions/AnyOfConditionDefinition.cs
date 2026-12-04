namespace NullByte.Content.Conditions;

/// <summary>
/// Requires at least one child condition to be satisfied.
/// </summary>
public sealed record AnyOfConditionDefinition : ConditionDefinition
{
    public IReadOnlyList<ConditionDefinition?>? Conditions { get; init; } = [];
}
