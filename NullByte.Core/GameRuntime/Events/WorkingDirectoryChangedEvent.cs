namespace NullByte.Core.GameRuntime.Events;

/// <summary>Published when the player's working directory changes.</summary>
public sealed record WorkingDirectoryChangedEvent(
    long Sequence,
    string CurrentDirectory) : GameEvent(Sequence);
