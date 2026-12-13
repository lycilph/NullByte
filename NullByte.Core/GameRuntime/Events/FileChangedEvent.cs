namespace NullByte.Core.GameRuntime.Events;

/// <summary>
/// Published when a virtual file or directory changes on a server (created, changed
/// or deleted). Changes made within one tick are coalesced per path before publication.
/// </summary>
public sealed record FileChangedEvent(
    long Sequence,
    Guid ServerId,
    string Hostname,
    string Path,
    string Kind,
    bool IsDirectory) : GameEvent(Sequence);
