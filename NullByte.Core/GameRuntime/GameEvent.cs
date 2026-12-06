namespace NullByte.Core.GameRuntime;

/// <summary>
/// Immutable occurrence published after its state transition has been applied.
/// Sequence numbers are monotonically increasing within one game instance.
/// </summary>
public abstract record GameEvent(long Sequence);
