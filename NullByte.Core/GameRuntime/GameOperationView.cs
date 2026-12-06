namespace NullByte.Core.GameRuntime;

/// <summary>
/// Immutable progress information for an active world-managed operation.
/// </summary>
public sealed record GameOperationView(
    string Id,
    string Type,
    string Target,
    Actor Owner,
    TimeSpan Elapsed,
    TimeSpan Duration);
