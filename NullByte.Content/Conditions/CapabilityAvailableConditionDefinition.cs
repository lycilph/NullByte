namespace NullByte.Content.Conditions;

/// <summary>
/// Requires the referenced capability to be available.
/// </summary>
public sealed record CapabilityAvailableConditionDefinition : ConditionDefinition
{
    public string CapabilityId { get; init; } = string.Empty;
}
