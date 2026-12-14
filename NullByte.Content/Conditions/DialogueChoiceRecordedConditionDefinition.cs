namespace NullByte.Content.Conditions;

/// <summary>Requires a reply choice to have been committed for the referenced dialogue entry.</summary>
public sealed record DialogueChoiceRecordedConditionDefinition : ConditionDefinition
{
    public string EntryId { get; init; } = string.Empty;
    public string ReplyId { get; init; } = string.Empty;
}
