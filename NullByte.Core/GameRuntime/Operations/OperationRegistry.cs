using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Operations;

/// <summary>
/// The timed operations that are currently running. Owned by the game-state owner thread.
/// </summary>
internal sealed class OperationRegistry
{
    private readonly List<ITimedOperation> operations = [];

    public IReadOnlyList<ITimedOperation> Active => operations;

    public void AddRange(IEnumerable<ITimedOperation> newOperations) => operations.AddRange(newOperations);

    public bool IsOwnedBy(string operationId, Actor actor) =>
        operations.Exists(operation => operation.Id == operationId && operation.Owner == actor);

    public int CountOwnedBy(Actor actor) =>
        operations.Count(operation => operation.Owner == actor);

    public bool Cancel(string operationId, Actor actor) =>
        operations.RemoveAll(operation =>
            operation.Id == operationId && operation.Owner == actor && operation.Cancel()) > 0;

    public int CancelOwnedBy(Actor actor) =>
        operations.RemoveAll(operation => operation.Owner == actor && operation.Cancel());

    /// <summary>
    /// Advances every operation by one step and removes the ones that completed.
    /// Operations are visited in start order, so same-step completions publish in start order.
    /// </summary>
    public void Advance(GameState state, TimeSpan elapsedTime, OperationContext context) =>
        operations.RemoveAll(operation => operation.Advance(state, elapsedTime, context));

    public void Clear() => operations.Clear();
}
