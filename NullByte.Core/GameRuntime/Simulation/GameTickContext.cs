namespace NullByte.Core.GameRuntime.Simulation;

/// <summary>
/// Stages ordered events produced while processing one tick's consequences.
/// </summary>
public sealed class GameTickContext
{
    private readonly Func<Func<long, GameEvent>, GameEvent> stageEvent;
    private readonly List<GameEvent> pendingEvents = [];
    private int isOpen = 1;

    internal GameTickContext(Func<Func<long, GameEvent>, GameEvent> stageEvent)
    {
        ArgumentNullException.ThrowIfNull(stageEvent);
        this.stageEvent = stageEvent;
    }

    /// <summary>
    /// Stages an immutable event for publication with the current tick.
    /// The runtime assigns its sequence number when the event is published.
    /// </summary>
    public void PublishEvent<TEvent>(Func<long, TEvent> eventFactory)
        where TEvent : GameEvent
    {
        ArgumentNullException.ThrowIfNull(eventFactory);

        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Tick events can only be staged while consequences are being processed.");

        pendingEvents.Add(stageEvent(sequence => eventFactory(sequence)));
    }

    internal IReadOnlyList<GameEvent> PendingEvents => pendingEvents;

    internal void Complete() => Volatile.Write(ref isOpen, 0);
}
