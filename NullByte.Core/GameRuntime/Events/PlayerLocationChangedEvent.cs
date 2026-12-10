namespace NullByte.Core.GameRuntime.Events;

/// <summary>Published when the player's active server or its root-access state changes.</summary>
public sealed record PlayerLocationChangedEvent(
    long Sequence,
    string? Hostname,
    bool HasRootAccess) : GameEvent(Sequence);
