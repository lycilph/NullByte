namespace NullByte.Core.GameRuntime.Time;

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
    private long simulationTick;
    private GameClockState state;
    private double speedMultiplier = 1.0;
    private TimeSpan accumulatedTime;
    private TimeSpan simulationTime;

    public GameClock() : this(TimeProvider.System) { }

    public GameClock(GameClockRestoreState restoreState)
        : this(TimeProvider.System, restoreState)
    {
    }

    internal GameClock(TimeProvider timeProvider)
        : this(timeProvider, null)
    {
    }

    internal GameClock(TimeProvider timeProvider, GameClockRestoreState? restoreState)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        this.timeProvider = timeProvider;
        lastTimestamp = timeProvider.GetTimestamp();

        if (restoreState is not null)
        {
            simulationTime = restoreState.SimulationTime;
            accumulatedTime = restoreState.AccumulatedTime;
            simulationTick = restoreState.SimulationTick;
            speedMultiplier = restoreState.SpeedMultiplier;
        }

        // A restored session starts running. The save captures simulation progress and
        // speed, not an in-memory pause state or any pending operations.
        state = GameClockState.Running;
    }

    public GameClockState State { get { lock (sync) return state; } }
    public double SpeedMultiplier { get { lock (sync) return speedMultiplier; } }

    /// <summary>Gets the number of successfully completed fixed simulation steps.</summary>
    public long SimulationTick { get { lock (sync) return simulationTick; } }

    /// <summary>Gets complete and fractional game time waiting to be simulated.</summary>
    public TimeSpan AccumulatedTime { get { lock (sync) return accumulatedTime; } }

    /// <summary>Gets the amount of game time successfully simulated.</summary>
    public TimeSpan SimulationTime { get { lock (sync) return simulationTime; } }

    /// <summary>Captures all persisted clock values under one synchronization boundary.</summary>
    public GameClockRestoreState CaptureRestoreState()
    {
        lock (sync)
            return new GameClockRestoreState(simulationTime, accumulatedTime, simulationTick, speedMultiplier);
    }

    public void Start() => ChangeState(GameClockState.Running);
    public void Pause() => ChangeState(GameClockState.Paused);
    public void Resume() => ChangeState(GameClockState.Running);
    public void Stop() => ChangeState(GameClockState.Stopped);

    public void SetSpeedMultiplier(double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(multiplier), "The game speed multiplier must be finite and non-negative.");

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
            return state == GameClockState.Running && speedMultiplier > 0 && accumulatedTime >= stepDuration;
    }

    internal void CompleteStep(TimeSpan stepDuration)
    {
        lock (sync)
        {
            if (stepDuration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(stepDuration));
            if (accumulatedTime < stepDuration)
                throw new InvalidOperationException("The game clock does not have a complete simulation step available.");

            var nextSimulationTime = checked(simulationTime + stepDuration);
            var nextSimulationTick = checked(simulationTick + 1);
            accumulatedTime -= stepDuration;
            simulationTime = nextSimulationTime;
            simulationTick = nextSimulationTick;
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

            var realTicks = remainingTicks / speedMultiplier;
            if (!double.IsFinite(realTicks) || realTicks >= TimeSpan.MaxValue.Ticks)
                return TimeSpan.MaxValue;

            return TimeSpan.FromTicks(Math.Max(1, (long)Math.Ceiling(realTicks)));
        }
    }

    private void ChangeState(GameClockState newState)
    {
        lock (sync)
        {
            SampleElapsedTime();
            state = newState;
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
