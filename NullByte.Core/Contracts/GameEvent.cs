namespace NullByte.Core;

public abstract record GameEvent
{
    public long Sequence { get; init; }
}
