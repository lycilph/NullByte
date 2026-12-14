namespace NullByte.Content.Conditions;

/// <summary>Requires the player to own the referenced program.</summary>
public sealed record ProgramOwnedConditionDefinition : ConditionDefinition
{
    public string ProgramId { get; init; } = string.Empty;
}
