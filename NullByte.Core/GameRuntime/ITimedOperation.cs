using NullByte.Domain;
using NullByte.Domain.Facts;

namespace NullByte.Core.GameRuntime;

internal interface ITimedOperation
{
    Actor Owner { get; }
    string Id { get; }
    string Type { get; }
    string Target { get; }
    TimeSpan Duration { get; }
    TimeSpan Elapsed { get; }
    bool Advance(
        GameState state,
        TimeSpan elapsedTime,
        Action<IGameFact> publishFact,
        Action<Func<long, GameEvent>> publishEvent);
    bool Cancel();
}

internal sealed class TimedOperation<TResult> : ITimedOperation
{
    private readonly Func<GameState, TResult> completion;
    private readonly Action<TResult, Action<IGameFact>, Action<Func<long, GameEvent>>>? onCompleted;
    private TimeSpan elapsed;
    private bool completed;

    public TimedOperation(
        Actor owner,
        string type,
        string target,
        TimeSpan duration,
        Func<GameState, TResult> completion,
        Action<TResult, Action<IGameFact>, Action<Func<long, GameEvent>>>? onCompleted)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(type);
        ArgumentException.ThrowIfNullOrWhiteSpace(target);
        if (duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration));
        ArgumentNullException.ThrowIfNull(completion);

        Owner = owner;
        Type = type;
        Target = target;
        Duration = duration;
        this.completion = completion;
        this.onCompleted = onCompleted;
        Id = Guid.NewGuid().ToString("N");
        CompletionSource = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Actor Owner { get; }
    public string Id { get; }
    public string Type { get; }
    public string Target { get; }
    public TimeSpan Duration { get; }
    public TimeSpan Elapsed => elapsed;
    public Task<TResult> Completion => CompletionSource.Task;
    private TaskCompletionSource<TResult> CompletionSource { get; }

    public bool Cancel()
    {
        if (completed)
            return false;

        completed = true;
        CompletionSource.TrySetCanceled();
        return true;
    }

    public bool Advance(
        GameState state,
        TimeSpan elapsedTime,
        Action<IGameFact> publishFact,
        Action<Func<long, GameEvent>> publishEvent)
    {
        if (completed)
            return true;
        if (elapsedTime <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsedTime));

        elapsed = elapsedTime >= Duration - elapsed ? Duration : elapsed + elapsedTime;
        if (elapsed < Duration)
            return false;

        completed = true;
        try
        {
            var result = completion(state);
            onCompleted?.Invoke(result, publishFact, publishEvent);
            CompletionSource.TrySetResult(result);
        }
        catch (Exception exception)
        {
            CompletionSource.TrySetException(exception);
        }

        return true;
    }
}
