namespace NullByte.Core.GameRuntime;

/// <summary>
/// Authoritative metadata and event staging associated with one accepted command.
/// </summary>
public sealed class CommandContext
{
    private readonly Func<Func<long, GameEvent>, GameEvent> createEvent;
    private readonly List<GameEvent> pendingEvents = [];
    private int isOpen = 1;

    internal CommandContext(
        Actor actor,
        Func<Func<long, GameEvent>, GameEvent> createEvent)
    {
        if (!actor.IsValid)
            throw new ArgumentException("The actor identity is invalid.", nameof(actor));

        ArgumentNullException.ThrowIfNull(createEvent);

        Actor = actor;
        this.createEvent = createEvent;
    }

    public Actor Actor { get; }

    /// <summary>
    /// Stages an immutable event for publication if the command succeeds.
    /// The runtime assigns its sequence number.
    /// </summary>
    public void PublishEvent<TEvent>(Func<long, TEvent> eventFactory)
        where TEvent : GameEvent
    {
        ArgumentNullException.ThrowIfNull(eventFactory);

        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Command events can only be staged while the handler is executing.");

        pendingEvents.Add(createEvent(sequence => eventFactory(sequence)));
    }

    internal IReadOnlyList<GameEvent> PendingEvents => pendingEvents;

    internal void Complete() => Volatile.Write(ref isOpen, 0);
}
