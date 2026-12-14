using NullByte.Content.Conditions;
using System.Diagnostics;

namespace NullByte.Content.Progression;

/// <summary>
/// Defines an action or feature that may become available to the player.
/// Availability is derived from runtime state by evaluating this optional condition.
/// </summary>
[DebuggerDisplay("{Id,nq}: {Name,nq}")]
public sealed record CapabilityDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public bool InitiallyAvailable { get; init; }
    public ConditionDefinition? UnlockCondition { get; init; }
}
