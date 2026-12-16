using System.Text.Json;

namespace NullByte.Content.Conditions;

/// <summary>A typed comparison against one declared field in a fact payload.</summary>
public sealed record FactPayloadFilterDefinition
{
    public string Field { get; init; } = string.Empty;
    public string Operator { get; init; } = "equals";
    public JsonElement Value { get; init; }
}
