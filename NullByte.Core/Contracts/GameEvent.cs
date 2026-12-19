namespace NullByte.Core.Contracts;

public abstract record GameEvent
{
    public long Sequence { get; init; }
}
