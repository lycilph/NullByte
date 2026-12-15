using NullByte.Content.Conditions;
using System.Diagnostics;

namespace NullByte.Content.Progression;

/// <summary>
/// Defines a progression milestone triggered by a code-owned gameplay fact.
/// </summary>
[DebuggerDisplay("{Id,nq}: {Name,nq}")]
public sealed record MilestoneDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string FactId { get; init; } = string.Empty;
    public IReadOnlyList<FactPayloadFilterDefinition?>? Filters { get; init; } = [];
    public IReadOnlyList<string?>? GrantedCapabilityIds { get; init; } = [];
    public string? NarrativeEventId { get; init; }
}
