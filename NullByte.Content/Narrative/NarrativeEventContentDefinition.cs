using NullByte.Content.Conditions;
using System.Text.Json;

namespace NullByte.Content.Narrative;

/// <summary>Root of authored narrative event content.</summary>
public sealed record NarrativeEventContentDefinition
{
    public IReadOnlyList<NarrativeEventDefinition?>? Events { get; init; } = [];
}

/// <summary>A fact-triggered, authored SYSTEM message.</summary>
public sealed record NarrativeEventDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Act { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string FactId { get; init; } = string.Empty;
    public string? MilestoneId { get; init; }
    public string Message { get; init; } = string.Empty;
    public ConditionDefinition? Requirements { get; init; }
    public string DeliveryScope { get; init; } = "run";
    public IReadOnlyList<FactPayloadFilterDefinition?>? Filters { get; init; } = [];
}

/// <summary>A typed comparison against one declared field in a fact payload.</summary>
public sealed record FactPayloadFilterDefinition
{
    public string Field { get; init; } = string.Empty;
    public string Operator { get; init; } = "equals";
    public JsonElement Value { get; init; }
}
