namespace NullByte.Content.Conditions;

/// <summary>Requires the player to have recorded the referenced file discovery.</summary>
public sealed record DiscoveryReadConditionDefinition : ConditionDefinition
{
    public string DiscoveryId { get; init; } = string.Empty;
}
