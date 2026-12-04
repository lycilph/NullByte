using NullByte.Content.Conditions;

namespace NullByte.Content.Progression;

/// <summary>
/// Defines an authored tool that can be acquired by the player and grants capabilities.
/// Ownership and effective capability state are maintained by the runtime.
/// </summary>
public sealed record ProgramDefinition
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public decimal Price { get; init; }
    public ConditionDefinition? PurchaseCondition { get; init; }
    public IReadOnlyList<string?>? GrantedCapabilityIds { get; init; } = [];
}
