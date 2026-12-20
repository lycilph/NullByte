namespace NullByte.Core.Gameplay.Progression;

internal sealed class NarrativeEntryState(
    long id,
    string definitionId,
    string text,
    ProgressionScope scope)
{
    public long Id { get; } = id;

    public string DefinitionId { get; } = definitionId;

    public string Text { get; } = text;

    public ProgressionScope Scope { get; } = scope;

    public bool Seen { get; set; }
}
