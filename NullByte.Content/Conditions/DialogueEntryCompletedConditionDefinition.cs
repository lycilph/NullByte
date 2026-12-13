namespace NullByte.Content.Conditions;

/// <summary>Requires the player to have completed the referenced dialogue entry.</summary>
public sealed record DialogueEntryCompletedConditionDefinition : ConditionDefinition
{
    public string EntryId { get; init; } = string.Empty;
}
