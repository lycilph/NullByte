namespace NullByte.Core.Time;

/// <summary>
/// Describes the lifecycle state of the game clock.
/// </summary>
public enum GameClockState
{
    Stopped,
    Running,
    Paused
}

/// <summary>
/// Tracks elapsed game time using a monotonic time source.
/// </summary>
/// <remarks>
/// The clock measures time only. It does not advance or mutate game state.
/// All operations are expected to be called by the owning application thread.
/// </remarks>
public sealed class GameClock
{
    private readonly TimeProvider timeProvider;
    private TimeSpan accumulatedElapsed;
    private long startedAtTimestamp;
    private double speedMultiplier = 1.0;

    public GameClock(TimeProvider? timeProvider = null)
    {
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public GameClockState State { get; private set; } = GameClockState.Stopped;

    /// <summary>
    /// Gets or sets the rate at which game time advances relative to real time.
    /// A value of 1.0 is normal speed; zero freezes game-time advancement.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The value is negative, NaN or infinite.
    /// </exception>
    public double SpeedMultiplier
    {
        get => speedMultiplier;
        set
        {
            if (!double.IsFinite(value) || value < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "The speed multiplier must be finite and non-negative.");
            }

            if (value == speedMultiplier)
            {
                return;
            }

            CommitElapsedTime();
            speedMultiplier = value;
        }
    }

    public TimeSpan Elapsed =>
        State == GameClockState.Running
            ? AddWithSaturation(accumulatedElapsed, Scale(timeProvider.GetElapsedTime(startedAtTimestamp), speedMultiplier))
            : accumulatedElapsed;

    /// <summary>
    /// Starts a new game clock, resetting elapsed game time to zero.
    /// The configured speed multiplier is retained.
    /// </summary>
    public void Start()
    {
        accumulatedElapsed = TimeSpan.Zero;
        startedAtTimestamp = timeProvider.GetTimestamp();
        State = GameClockState.Running;
    }

    /// <summary>
    /// Pauses the clock. Time spent paused is not included in elapsed game time.
    /// </summary>
    public void Pause()
    {
        if (State != GameClockState.Running)
        {
            return;
        }

        CommitElapsedTime();
        State = GameClockState.Paused;
    }

    /// <summary>
    /// Resumes a paused clock without including the paused interval.
    /// </summary>
    public void Resume()
    {
        if (State != GameClockState.Paused)
        {
            return;
        }

        startedAtTimestamp = timeProvider.GetTimestamp();
        State = GameClockState.Running;
    }

    /// <summary>
    /// Stops the clock while retaining the elapsed time accumulated so far.
    /// </summary>
    public void Stop()
    {
        if (State == GameClockState.Running)
        {
            CommitElapsedTime();
        }

        State = GameClockState.Stopped;
    }

    /// <summary>
    /// Resets the clock to zero and leaves it stopped.
    /// The configured speed multiplier is retained.
    /// </summary>
    public void Reset()
    {
        accumulatedElapsed = TimeSpan.Zero;
        State = GameClockState.Stopped;
    }

    private void CommitElapsedTime()
    {
        if (State != GameClockState.Running)
        {
            return;
        }

        accumulatedElapsed = Elapsed;
        startedAtTimestamp = timeProvider.GetTimestamp();
    }

    private static TimeSpan Scale(TimeSpan duration, double multiplier)
    {
        if (multiplier == 0 || duration == TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        var scaledTicks = duration.Ticks * multiplier;

        if (scaledTicks >= TimeSpan.MaxValue.Ticks)
        {
            return TimeSpan.MaxValue;
        }

        return TimeSpan.FromTicks((long)scaledTicks);
    }

    private static TimeSpan AddWithSaturation(TimeSpan left, TimeSpan right)
    {
        if (right.Ticks > TimeSpan.MaxValue.Ticks - left.Ticks)
        {
            return TimeSpan.MaxValue;
        }

        return left + right;
    }
}
