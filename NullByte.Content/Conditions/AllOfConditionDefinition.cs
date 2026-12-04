namespace NullByte.Content.Conditions;

/// <summary>
/// Requires every child condition to be satisfied.
/// </summary>
public sealed record AllOfConditionDefinition : ConditionDefinition
{
    public IReadOnlyList<ConditionDefinition?>? Conditions { get; init; } = [];
}
