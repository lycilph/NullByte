using System.Diagnostics;

namespace NullByte.Core.Gameplay.Chronicle;

[DebuggerDisplay("#{Id} {DefinitionId}, lifetime = {Lifetime}, seen = {Seen}")]
internal sealed class NarrativeEntryState(
    long id,
    string definitionId,
    string text,
    Lifetime lifetime)
{
    public long Id { get; } = id;

    public string DefinitionId { get; } = definitionId;

    public string Text { get; } = text;

    public Lifetime Lifetime { get; } = lifetime;

    public bool Seen { get; set; }
}
