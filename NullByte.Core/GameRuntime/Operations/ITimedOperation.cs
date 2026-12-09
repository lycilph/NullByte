using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Operations;

internal interface ITimedOperation
{
    Actor Owner { get; }
    string Id { get; }
    string Type { get; }
    string Target { get; }
    TimeSpan Duration { get; }
    TimeSpan Elapsed { get; }
    bool Advance(GameState state, TimeSpan elapsedTime, OperationContext context);
    bool Cancel();
}

internal sealed class TimedOperation<TResult> : ITimedOperation
{
    private readonly Func<GameState, TResult> completion;
    private readonly Action<TResult, OperationContext>? onCompleted;
    private TimeSpan elapsed;
    private bool completed;

    public TimedOperation(
        Actor owner,
        string type,
        string target,
        TimeSpan duration,
        Func<GameState, TResult> completion,
        Action<TResult, OperationContext>? onCompleted)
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
        Id = Guid.NewGuid().ToString("D");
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

    public bool Advance(GameState state, TimeSpan elapsedTime, OperationContext context)
    {
        if (completed)
            return true;
        if (elapsedTime <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsedTime));

        elapsed = elapsedTime >= Duration - elapsed ? Duration : elapsed + elapsedTime;
        if (elapsed < Duration)
            return false;

        completed = true;

        TResult result;
        try
        {
            result = completion(state);
        }
        catch (Exception exception)
        {
            context.ReportFailure(exception);
            CompletionSource.TrySetException(exception);
            return true;
        }

        // The completion has already changed the game state, so the caller must see that result
        // even if staging the follow-up output fails; the failure is reported instead of hidden.
        try
        {
            onCompleted?.Invoke(result, context);
        }
        catch (Exception exception)
        {
            context.ReportFailure(exception);
        }

        CompletionSource.TrySetResult(result);
        return true;
    }
}
