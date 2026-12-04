namespace NullByte.Core.Time;

/// <summary>
/// Schedules fixed-duration simulation updates using elapsed game time.
/// </summary>
/// <remarks>
/// Updates are sequential and must have a single caller. <see cref="RunAsync"/> provides
/// that serialized scheduler. The simulation callback is synchronous and must not access
/// presentation objects. Complete steps beyond <see cref="MaxStepsPerUpdate"/> remain
/// queued in the accumulator and are processed by later updates.
/// </remarks>
public sealed class GameLoop
{
    /// <summary>
    /// Gets the initial simulation step duration (20 updates per game-time second).
    /// </summary>
    public static TimeSpan DefaultFixedStep { get; } = TimeSpan.FromMilliseconds(50);

    private readonly GameClock clock;
    private readonly FixedTimestepAccumulator accumulator;
    private readonly Action<TimeSpan> advanceSimulation;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan updateInterval;
    private TimeSpan lastObservedElapsed;
    private bool hasObservedElapsed;
    private int isRunning;
    private int isUpdating;

    public GameLoop(
        GameClock clock,
        FixedTimestepAccumulator accumulator,
        Action<TimeSpan> advanceSimulation,
        TimeProvider? timeProvider = null,
        TimeSpan? updateInterval = null,
        int maxStepsPerUpdate = 5)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(accumulator);
        ArgumentNullException.ThrowIfNull(advanceSimulation);

        var interval = updateInterval ?? TimeSpan.FromMilliseconds(16);
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(updateInterval), "The update interval must be positive.");
        }

        if (maxStepsPerUpdate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxStepsPerUpdate), "The maximum steps per update must be positive.");
        }

        this.clock = clock;
        this.accumulator = accumulator;
        this.advanceSimulation = advanceSimulation;
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.updateInterval = interval;
        MaxStepsPerUpdate = maxStepsPerUpdate;
    }

    public int MaxStepsPerUpdate { get; }

    /// <summary>
    /// Runs the scheduler until cancellation. The game clock must already be running.
    /// </summary>
    public async Task RunAsync(CancellationToken cancellationToken = default)
    {
        if (clock.State != GameClockState.Running)
        {
            throw new InvalidOperationException("The game clock must be running before the game loop starts.");
        }

        if (Interlocked.CompareExchange(ref isRunning, 1, 0) != 0)
        {
            throw new InvalidOperationException("The game loop is already running.");
        }

        try
        {
            InitializeSamplingBaseline();

            using var timer = new PeriodicTimer(updateInterval, timeProvider);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                ProcessUpdate();
            }
        }
        finally
        {
            Volatile.Write(ref isRunning, 0);
        }
    }

    /// <summary>
    /// Processes one scheduler update. Calls must be serialized with any running scheduler.
    /// </summary>
    /// <returns>The number of simulation steps executed during this update.</returns>
    public int Update()
    {
        if (Volatile.Read(ref isRunning) != 0)
        {
            throw new InvalidOperationException("The running scheduler owns game loop updates.");
        }

        return ProcessUpdate();
    }

    private int ProcessUpdate()
    {
        if (Interlocked.CompareExchange(ref isUpdating, 1, 0) != 0)
        {
            throw new InvalidOperationException("Game loop updates must not run concurrently.");
        }

        try
        {
            if (clock.State != GameClockState.Running)
            {
                return 0;
            }

            var elapsed = clock.Elapsed;
            if (!hasObservedElapsed)
            {
                lastObservedElapsed = elapsed;
                hasObservedElapsed = true;
                return 0;
            }

            if (elapsed < lastObservedElapsed)
            {
                // A new clock interval has started. Do not carry backlog into the new session.
                accumulator.Reset();
                lastObservedElapsed = elapsed;
                return 0;
            }

            accumulator.AddElapsed(elapsed - lastObservedElapsed);
            lastObservedElapsed = elapsed;

            var stepsToRun = (int)Math.Min(accumulator.AvailableSteps, MaxStepsPerUpdate);
            for (var step = 0; step < stepsToRun; step++)
            {
                // Consume only after successful simulation so a failure does not discard this step.
                advanceSimulation(accumulator.FixedStep);
                accumulator.ConsumeSteps(1);
            }

            return stepsToRun;
        }
        finally
        {
            Volatile.Write(ref isUpdating, 0);
        }
    }

    private void InitializeSamplingBaseline()
    {
        if (Interlocked.CompareExchange(ref isUpdating, 1, 0) != 0)
        {
            throw new InvalidOperationException("The game loop cannot start while an update is in progress.");
        }

        try
        {
            if (hasObservedElapsed)
            {
                return;
            }

            accumulator.Reset();
            lastObservedElapsed = clock.Elapsed;
            hasObservedElapsed = true;
        }
        finally
        {
            Volatile.Write(ref isUpdating, 0);
        }
    }
}
