using System.Diagnostics;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Immutable progress information for an active world-managed operation.
/// </summary>
[DebuggerDisplay("{Type,nq} -> {Target,nq} ({Elapsed,nq}/{Duration,nq})")]
public sealed record GameOperationView(
    string Id,
    string Type,
    string Target,
    Actor Owner,
    TimeSpan Elapsed,
    TimeSpan Duration);
