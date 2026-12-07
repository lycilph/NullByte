using NullByte.Domain;
using NullByte.Domain.Facts;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Authoritative metadata and event staging associated with one accepted command.
/// </summary>
public sealed class CommandContext
{
    private readonly Func<Func<long, GameEvent>, GameEvent> stageEvent;
    private readonly OperationRegistry operations;
    private readonly List<GameEvent> pendingEvents = [];
    private readonly List<IGameFact> pendingFacts = [];
    private readonly List<ITimedOperation> pendingOperations = [];
    private int isOpen = 1;

    internal CommandContext(
        Actor actor,
        Func<Func<long, GameEvent>, GameEvent> stageEvent,
        OperationRegistry operations)
    {
        if (!actor.IsValid)
            throw new ArgumentException("The actor identity is invalid.", nameof(actor));

        ArgumentNullException.ThrowIfNull(stageEvent);
        ArgumentNullException.ThrowIfNull(operations);

        Actor = actor;
        this.stageEvent = stageEvent;
        this.operations = operations;
    }

    public Actor Actor { get; }

    /// <summary>
    /// Stages an immutable event for publication if the command succeeds.
    /// The runtime assigns its sequence number when the event is published.
    /// </summary>
    public void PublishEvent<TEvent>(Func<long, TEvent> eventFactory)
        where TEvent : GameEvent
    {
        ArgumentNullException.ThrowIfNull(eventFactory);

        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Command events can only be staged while the handler is executing.");

        pendingEvents.Add(stageEvent(sequence => eventFactory(sequence)));
    }

    /// <summary>
    /// Stages a typed domain fact for consequence processing if the command succeeds.
    /// </summary>
    public void PublishFact(IGameFact fact)
    {
        ArgumentNullException.ThrowIfNull(fact);

        if (string.IsNullOrWhiteSpace(fact.Id))
            throw new ArgumentException("A game fact must have a stable identifier.", nameof(fact));

        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Command facts can only be staged while the handler is executing.");

        pendingFacts.Add(fact);
    }

    public Task<TResult> StartOperation<TResult>(
        string type,
        string target,
        TimeSpan duration,
        Func<GameState, TResult> completion,
        Action<TResult, OperationContext>? onCompleted = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        ArgumentNullException.ThrowIfNull(completion);
        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Operations can only be registered while the handler is executing.");

        var operation = new TimedOperation<TResult>(Actor, type, target, duration, completion, onCompleted);
        pendingOperations.Add(operation);
        return operation.Completion;
    }

    public bool CancelOperation(string operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Operations can only be canceled while the handler is executing.");

        return operations.Cancel(operationId, Actor);
    }

    public int CancelOwnedOperations()
    {
        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Operations can only be canceled while the handler is executing.");

        return operations.CancelOwnedBy(Actor);
    }

    internal IReadOnlyList<GameEvent> PendingEvents => pendingEvents;

    internal IReadOnlyList<IGameFact> PendingFacts => pendingFacts;

    internal IReadOnlyList<ITimedOperation> PendingOperations => pendingOperations;

    internal void Complete() => Volatile.Write(ref isOpen, 0);
}
