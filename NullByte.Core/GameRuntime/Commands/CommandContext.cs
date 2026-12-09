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
    private readonly List<Action> pendingCancellations = [];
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

    /// <summary>
    /// Requests cancellation of one running operation owned by the command's actor. Like events,
    /// facts and new operations, the cancellation is staged and only takes effect if the command
    /// is not discarded. Returns whether there was an operation to cancel.
    /// </summary>
    public bool CancelOperation(string operationId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Operations can only be canceled while the handler is executing.");

        if (!operations.IsOwnedBy(operationId, Actor))
            return false;

        pendingCancellations.Add(() => operations.Cancel(operationId, Actor));
        return true;
    }

    /// <summary>
    /// Requests cancellation of every running operation owned by the command's actor, staged as
    /// described for <see cref="CancelOperation"/>. Returns how many operations will be canceled.
    /// </summary>
    public int CancelOwnedOperations()
    {
        if (Volatile.Read(ref isOpen) == 0)
            throw new InvalidOperationException("Operations can only be canceled while the handler is executing.");

        var count = operations.CountOwnedBy(Actor);
        if (count > 0)
            pendingCancellations.Add(() => operations.CancelOwnedBy(Actor));

        return count;
    }

    internal IReadOnlyList<GameEvent> PendingEvents => pendingEvents;

    internal IReadOnlyList<IGameFact> PendingFacts => pendingFacts;

    internal IReadOnlyList<ITimedOperation> PendingOperations => pendingOperations;

    internal void ApplyCancellations()
    {
        foreach (var cancellation in pendingCancellations)
            cancellation();

        pendingCancellations.Clear();
    }

    internal void Complete() => Volatile.Write(ref isOpen, 0);
}
