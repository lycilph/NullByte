namespace NullByte.Core.Simulation;

/// <summary>
/// Completes asynchronous delays according to successfully processed simulation time.
/// </summary>
/// <remarks>
/// Scheduling and updates are game-thread-only. Time advances only after a fixed simulation
/// step succeeds. Cancellation may be requested from any thread.
/// </remarks>
internal sealed class GameScheduler
{
    private readonly Action verifyGameThread;
    private readonly PriorityQueue<ScheduledDelay, (long DueTicks, long Sequence)> delays = new();
    private long nextSequence;
    private TimeSpan processedGameTime;
    private bool isCompleted;

    public GameScheduler(Action verifyGameThread)
    {
        this.verifyGameThread = verifyGameThread ?? throw new ArgumentNullException(nameof(verifyGameThread));
    }

    public TimeSpan ProcessedGameTime
    {
        get
        {
            verifyGameThread();
            return processedGameTime;
        }
    }

    public int PendingCount
    {
        get
        {
            verifyGameThread();
            return delays.UnorderedItems.Count(item => !item.Element.IsCompleted);
        }
    }

    public Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken = default)
    {
        verifyGameThread();
        ObjectDisposedException.ThrowIf(isCompleted, this);

        if (duration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration), "Delay duration cannot be negative.");

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);

        var dueTime = AddWithSaturation(processedGameTime, duration);
        var delay = new ScheduledDelay(cancellationToken);
        delays.Enqueue(delay, (dueTime.Ticks, nextSequence++));
        return delay.Task;
    }

    /// <summary>
    /// Advances scheduler time after a fixed simulation step has completed successfully.
    /// </summary>
    internal void Advance(TimeSpan processedStep)
    {
        verifyGameThread();
        ObjectDisposedException.ThrowIf(isCompleted, this);

        if (processedStep <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(processedStep), "A processed simulation step must be positive.");

        processedGameTime = AddWithSaturation(processedGameTime, processedStep);
    }

    public int Update()
    {
        verifyGameThread();
        ObjectDisposedException.ThrowIf(isCompleted, this);

        RemoveCompletedDelays();
        var now = processedGameTime;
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
                break;

            delays.Dequeue();
            delay.TryComplete();
            delay.Dispose();
            processed++;
        }

        return processed;
    }

    /// <summary>
    /// Resets the scheduler timeline and cancels outstanding delays.
    /// </summary>
    internal void Reset()
    {
        verifyGameThread();
        CancelPendingDelays();
        processedGameTime = TimeSpan.Zero;
    }

    /// <summary>
    /// Aligns the scheduler timeline to a restored session time and cancels outstanding delays.
    /// Scheduled operations are not persisted in save files.
    /// </summary>
    internal void Restore(TimeSpan elapsedGameTime)
    {
        verifyGameThread();
        if (elapsedGameTime < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsedGameTime));

        CancelPendingDelays();
        processedGameTime = elapsedGameTime;
    }

    /// <summary>
    /// Cancels all outstanding delays and prevents new delays from being scheduled.
    /// Must be called by the owning game thread.
    /// </summary>
    public void Complete()
    {
        verifyGameThread();

        if (isCompleted)
            return;

        isCompleted = true;
        CancelPendingDelays();
    }

    private void CancelPendingDelays()
    {
        while (delays.TryDequeue(out var delay, out _))
        {
            delay.TryCancel();
            delay.Dispose();
        }
    }

    private void RemoveCompletedDelays()
    {
        if (!delays.UnorderedItems.Any(item => item.Element.IsCompleted))
            return;

        var remaining = delays.UnorderedItems
            .Where(item => !item.Element.IsCompleted)
            .Select(item => (item.Element, item.Priority))
            .ToArray();

        foreach (var item in delays.UnorderedItems.Where(item => item.Element.IsCompleted))
            item.Element.Dispose();

        delays.Clear();
        foreach (var item in remaining)
            delays.Enqueue(item.Element, item.Priority);
    }

    private static TimeSpan AddWithSaturation(TimeSpan left, TimeSpan right)
    {
        if (right.Ticks > TimeSpan.MaxValue.Ticks - left.Ticks)
            return TimeSpan.MaxValue;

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
                    registration.Dispose();
            }
        }

        public Task Task => completion.Task;
        public bool IsCompleted => completion.Task.IsCompleted;

        public void TryComplete() => completion.TrySetResult();

        public void TryCancel() => completion.TrySetCanceled();

        public void Dispose() => registration.Dispose();
    }
}
