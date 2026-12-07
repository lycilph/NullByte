namespace NullByte.Core.GameRuntime.Events;

/// <summary>
/// Immutable occurrence published after its state transition has been applied.
/// Sequence numbers are assigned at publication: they increase by one per published event
/// within one game instance, with no gaps.
/// </summary>
public abstract record GameEvent(long Sequence);
