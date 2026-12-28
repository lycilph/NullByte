using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Gameplay.Operations;

internal sealed class OperationsState
{
    private readonly List<OperationState> active = [];
    private long nextId = 1;

    public IReadOnlyList<OperationState> Active => active;

    public OperationState Start(OperationType type, ServerId? targetServerId, int threads, TimeSpan duration, Actor owner)
    {
        var operation = new OperationState(nextId++, owner, type, targetServerId, threads, duration);
        active.Add(operation);
        return operation;
    }

    public OperationState? FindOwned(long operationId, Actor owner) =>
        active.FirstOrDefault(operation => operation.Id == operationId && operation.Owner == owner);

    public bool Remove(OperationState operation) => active.Remove(operation);

    public IReadOnlyList<OperationState> RemoveOwned(Actor owner)
    {
        var removed = active.Where(operation => operation.Owner == owner).ToArray();
        foreach (var operation in removed)
            active.Remove(operation);
        return removed;
    }
}
