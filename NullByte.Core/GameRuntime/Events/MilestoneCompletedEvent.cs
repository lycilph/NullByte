using NullByte.Core.GameRuntime.Events;

namespace NullByte.Core.GameRuntime.Events;

/// <summary>Published when a fact completes a Tutorial milestone for the current run.</summary>
public sealed record MilestoneCompletedEvent(long Sequence, string MilestoneId) : GameEvent(Sequence);
