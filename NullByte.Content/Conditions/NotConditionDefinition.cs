namespace NullByte.Content.Conditions;

/// <summary>
/// Inverts the result of its child condition.
/// </summary>
public sealed record NotConditionDefinition : ConditionDefinition
{
    public ConditionDefinition? Condition { get; init; }
}
