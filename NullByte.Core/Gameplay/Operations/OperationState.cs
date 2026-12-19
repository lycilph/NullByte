using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Operations;

internal enum OperationType
{
    Hack
}

internal sealed class OperationState
{
    public OperationState(long id, Actor owner, OperationType type, string targetHostname, int threads, TimeSpan duration)
    {
        Id = id;
        Owner = owner;
        Type = type;
        TargetHostname = targetHostname;
        Threads = threads;
        Duration = duration;
    }

    public long Id { get; }

    public Actor Owner { get; }

    public OperationType Type { get; }

    public string TargetHostname { get; }

    public int Threads { get; }

    public TimeSpan Duration { get; }

    public TimeSpan Elapsed { get; private set; }

    public double Progress => Duration.Ticks <= 0
        ? 1d
        : Math.Clamp((double)Elapsed.Ticks / Duration.Ticks, 0d, 1d);

    public bool Advance(TimeSpan step)
    {
        if (step <= TimeSpan.Zero)
            return false;
        if (Elapsed >= Duration)
            return true;

        var remaining = Duration - Elapsed;
        Elapsed += step >= remaining ? remaining : step;
        return Elapsed >= Duration;
    }
}

internal sealed class OperationsState
{
    private readonly List<OperationState> active = [];
    private long nextId = 1;

    public IReadOnlyList<OperationState> Active => active;

    public OperationState Start(OperationType type, string targetHostname, int threads, TimeSpan duration, Actor owner)
    {
        var operation = new OperationState(nextId++, owner, type, targetHostname, threads, duration);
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
