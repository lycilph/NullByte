namespace NullByte.Core.Simulation;

/// <summary>
/// Completes asynchronous delays according to elapsed game time.
/// </summary>
/// <remarks>
/// Scheduling and updates are game-thread-only. Cancellation may be requested from any thread.
/// Delay continuations are never run inline by this scheduler; they resume through the
/// synchronization context captured by the awaiting operation.
/// </remarks>
public sealed class GameScheduler
{
    private readonly GameClock clock;
    private readonly Action verifyGameThread;
    private readonly PriorityQueue<ScheduledDelay, (long DueTicks, long Sequence)> delays = new();
    private long nextSequence;

    public GameScheduler(GameClock clock, Action verifyGameThread)
    {
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.verifyGameThread = verifyGameThread ?? throw new ArgumentNullException(nameof(verifyGameThread));
    }

    public int PendingCount
    {
        get
        {
            verifyGameThread();
            return delays.Count;
        }
    }

    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken = default)
    {
        verifyGameThread();

        if (duration < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(duration), "Delay duration cannot be negative.");
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled(cancellationToken);
        }

        var dueTime = AddWithSaturation(clock.Elapsed, duration);
        var delay = new ScheduledDelay(cancellationToken);
        delays.Enqueue(delay, (dueTime.Ticks, nextSequence++));
        return delay.Task;
    }

    public int Update()
    {
        verifyGameThread();

        var now = clock.Elapsed;
        var processed = 0;

        while (delays.TryPeek(out var delay, out var priority))
        {
            if (delay.IsCompleted)
            {
                delays.Dequeue();
                delay.Dispose();
                processed++;
                continue;
            }

            if (priority.DueTicks > now.Ticks)
            {
                break;
            }

            delays.Dequeue();
            delay.TryComplete();
            delay.Dispose();
            processed++;
        }

        return processed;
    }

    private static TimeSpan AddWithSaturation(TimeSpan left, TimeSpan right)
    {
        if (right.Ticks > TimeSpan.MaxValue.Ticks - left.Ticks)
        {
            return TimeSpan.MaxValue;
        }

        return left + right;
    }

    private sealed class ScheduledDelay : IDisposable
    {
        private readonly TaskCompletionSource completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly CancellationToken cancellationToken;
        private CancellationTokenRegistration registration;

        public ScheduledDelay(CancellationToken cancellationToken)
        {
            this.cancellationToken = cancellationToken;

            if (cancellationToken.CanBeCanceled)
            {
                registration = cancellationToken.Register(
                    static state =>
                    {
                        var scheduled = (ScheduledDelay)state!;
                        scheduled.completion.TrySetCanceled(scheduled.cancellationToken);
                    },
                    this);

                if (IsCompleted)
                {
                    registration.Dispose();
                }
            }
        }

        public Task Task => completion.Task;
        public bool IsCompleted => completion.Task.IsCompleted;

        public void TryComplete() => completion.TrySetResult();

        public void Dispose() => registration.Dispose();
    }
}

