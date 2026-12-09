using NullByte.Domain.Facts;

namespace NullByte.Core.GameRuntime.Operations;

/// <summary>
/// Stages the facts and events a timed operation publishes when it completes.
/// </summary>
public sealed class OperationContext
{
    private readonly Func<Func<long, GameEvent>, GameEvent> stageEvent;
    private readonly List<IGameFact> pendingFacts = [];
    private readonly List<GameEvent> pendingEvents = [];
    private readonly List<Exception> failures = [];
    private int isOpen = 1;

    internal OperationContext(Func<Func<long, GameEvent>, GameEvent> stageEvent)
    {
        ArgumentNullException.ThrowIfNull(stageEvent);
        this.stageEvent = stageEvent;
    }

    /// <summary>
    /// Stages a typed Domain fact for the consequence phase of the current tick.
    /// </summary>
    public void PublishFact(IGameFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);
        ThrowIfClosed();

        pendingFacts.Add(fact);
    }

    /// <summary>
    /// Stages an immutable event for publication with the current tick.
    /// The runtime assigns its sequence number when the event is published.
    /// </summary>
    public void PublishEvent<TEvent>(Func<long, TEvent> eventFactory)
        where TEvent : GameEvent
    {
        ArgumentNullException.ThrowIfNull(eventFactory);
        ThrowIfClosed();

        pendingEvents.Add(stageEvent(sequence => eventFactory(sequence)));
    }

    internal IReadOnlyList<IGameFact> PendingFacts => pendingFacts;

    internal IReadOnlyList<GameEvent> PendingEvents => pendingEvents;

    /// <summary>Exceptions thrown by operation callbacks while completing, in occurrence order.</summary>
    internal IReadOnlyList<Exception> Failures => failures;

    internal void ReportFailure(Exception exception) => failures.Add(exception);

    internal void Complete() => Volatile.Write(ref isOpen, 0);

    private void ThrowIfClosed()
    {
        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Operation output can only be staged while the operation is completing.");
    }
}
