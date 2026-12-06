namespace NullByte.Core.GameRuntime;

/// <summary>
/// Tracks scaled game time using a monotonic time source.
/// </summary>
/// <remarks>
/// The clock accumulates elapsed game time. The game loop consumes that time only
/// after a fixed simulation step has completed successfully.
/// </remarks>
public sealed class GameClock
{
    private readonly object sync = new();
    private readonly TimeProvider timeProvider;
    private long lastTimestamp;
    private GameClockState state;
    private double speedMultiplier = 1.0;
    private TimeSpan accumulatedTime;
    private TimeSpan simulationTime;

    public GameClock()
        : this(TimeProvider.System)
    {
    }

    internal GameClock(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.timeProvider = timeProvider;
        lastTimestamp = timeProvider.GetTimestamp();
        state = GameClockState.Running;
    }

    public GameClockState State
    {
        get
        {
            lock (sync)
                return state;
        }
    }

    public double SpeedMultiplier
    {
        get
        {
            lock (sync)
                return speedMultiplier;
        }
    }

    /// <summary>
    /// Gets complete and fractional game time waiting to be simulated.
    /// </summary>
    public TimeSpan AccumulatedTime
    {
        get
        {
            lock (sync)
                return accumulatedTime;
        }
    }

    /// <summary>
    /// Gets the amount of game time successfully simulated.
    /// </summary>
    public TimeSpan SimulationTime
    {
        get
        {
            lock (sync)
                return simulationTime;
        }
    }

    public void Start()
    {
        lock (sync)
        {
            SampleElapsedTime();
            state = GameClockState.Running;
        }
    }

    public void Pause()
    {
        lock (sync)
        {
            SampleElapsedTime();
            if (state == GameClockState.Running)
                state = GameClockState.Paused;
        }
    }

    public void Resume()
    {
        lock (sync)
        {
            SampleElapsedTime();
            if (state == GameClockState.Paused)
                state = GameClockState.Running;
        }
    }

    public void Stop()
    {
        lock (sync)
        {
            SampleElapsedTime();
            state = GameClockState.Stopped;
        }
    }

    public void SetSpeedMultiplier(double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier < 0)
            throw new ArgumentOutOfRangeException(
                nameof(multiplier),
                "The game speed multiplier must be finite and non-negative.");

        lock (sync)
        {
            SampleElapsedTime();
            speedMultiplier = multiplier;
        }
    }

    internal TimeSpan AccumulateElapsedTime()
    {
        lock (sync)
        {
            SampleElapsedTime();
            return accumulatedTime;
        }
    }

    internal bool HasAvailableStep(TimeSpan stepDuration)
    {
        lock (sync)
            return accumulatedTime >= stepDuration;
    }

    internal void CompleteStep(TimeSpan stepDuration)
    {
        lock (sync)
        {
            if (stepDuration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(stepDuration));

            if (accumulatedTime < stepDuration)
                throw new InvalidOperationException("The game clock does not have a complete simulation step available.");

            accumulatedTime -= stepDuration;
            simulationTime = checked(simulationTime + stepDuration);
        }
    }

    internal TimeSpan GetWaitDuration(TimeSpan stepDuration)
    {
        lock (sync)
        {
            if (state != GameClockState.Running || speedMultiplier == 0)
                return Timeout.InfiniteTimeSpan;

            var remainingTicks = stepDuration.Ticks - accumulatedTime.Ticks;
            if (remainingTicks <= 0)
                return TimeSpan.Zero;

            var realTicks = Math.Ceiling(remainingTicks / speedMultiplier);
            return TimeSpan.FromTicks(Math.Max(1, (long)Math.Min(realTicks, TimeSpan.MaxValue.Ticks)));
        }
    }

    private void SampleElapsedTime()
    {
        var timestamp = timeProvider.GetTimestamp();
        var elapsed = timeProvider.GetElapsedTime(lastTimestamp, timestamp);
        lastTimestamp = timestamp;

        if (state != GameClockState.Running || speedMultiplier == 0 || elapsed <= TimeSpan.Zero)
            return;

        var scaledTicks = elapsed.Ticks * speedMultiplier;
        if (!double.IsFinite(scaledTicks) || scaledTicks > TimeSpan.MaxValue.Ticks - accumulatedTime.Ticks)
            throw new InvalidOperationException("Accumulated game time exceeded the supported range.");

        accumulatedTime += TimeSpan.FromTicks((long)scaledTicks);
    }
}
