namespace NullByte.Content.Conditions;

/// <summary>
/// Requires the referenced milestone to have been completed.
/// </summary>
public sealed record MilestoneCompletedConditionDefinition : ConditionDefinition
{
    public string MilestoneId { get; init; } = string.Empty;
}
