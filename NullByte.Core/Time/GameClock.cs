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
/// Once bound, all reads and mutations must be performed by the owning game thread.
/// </remarks>
public sealed class GameClock
{
    private readonly TimeProvider timeProvider;
    private TimeSpan accumulatedElapsed;
    private long startedAtTimestamp;
    private double speedMultiplier = 1.0;
    private int ownerThreadId;

    public GameClock(TimeProvider? timeProvider = null)
    {
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    private GameClockState state = GameClockState.Stopped;

    public GameClockState State { get { VerifyAccess(); return state; } }

    /// <summary>
    /// Gets or sets the rate at which game time advances relative to real time.
    /// A value of 1.0 is normal speed; zero freezes game-time advancement.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The value is negative, NaN or infinite.
    /// </exception>
    public double SpeedMultiplier
    {
        get { VerifyAccess(); return speedMultiplier; }
        set
        {
            VerifyAccess();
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

    public TimeSpan Elapsed
    {
        get
        {
            VerifyAccess();
            return state == GameClockState.Running
            ? AddWithSaturation(accumulatedElapsed, Scale(timeProvider.GetElapsedTime(startedAtTimestamp), speedMultiplier))
            : accumulatedElapsed;
        }
    }

    /// <summary>
    /// Binds the clock to the current thread. Binding is one-time and subsequent access is thread-affine.
    /// </summary>
    public void BindToCurrentThread()
    {
        var currentThreadId = Environment.CurrentManagedThreadId;
        if (Interlocked.CompareExchange(ref ownerThreadId, currentThreadId, 0) != 0)
        {
            throw new InvalidOperationException("The game clock is already bound to a thread.");
        }
    }

    private void VerifyAccess()
    {
        var owner = Volatile.Read(ref ownerThreadId);
        if (owner != 0 && owner != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException("The game clock can only be accessed by its owning game thread.");
        }
    }

    /// <summary>
    /// Starts a new game clock, resetting elapsed game time to zero.
    /// The configured speed multiplier is retained.
    /// </summary>
    public void Start()
    {
        VerifyAccess();
        accumulatedElapsed = TimeSpan.Zero;
        startedAtTimestamp = timeProvider.GetTimestamp();
        state = GameClockState.Running;
    }

    /// <summary>
    /// Pauses the clock. Time spent paused is not included in elapsed game time.
    /// </summary>
    public void Pause()
    {
        VerifyAccess();
        if (state != GameClockState.Running)
        {
            return;
        }

        CommitElapsedTime();
        state = GameClockState.Paused;
    }

    /// <summary>
    /// Resumes a paused clock without including the paused interval.
    /// </summary>
    public void Resume()
    {
        VerifyAccess();
        if (state != GameClockState.Paused)
        {
            return;
        }

        startedAtTimestamp = timeProvider.GetTimestamp();
        state = GameClockState.Running;
    }

    /// <summary>
    /// Stops the clock while retaining the elapsed time accumulated so far.
    /// </summary>
    public void Stop()
    {
        VerifyAccess();
        if (state == GameClockState.Running)
        {
            CommitElapsedTime();
        }

        state = GameClockState.Stopped;
    }

    /// <summary>
    /// Resets the clock to zero and leaves it stopped.
    /// The configured speed multiplier is retained.
    /// </summary>
    public void Reset()
    {
        VerifyAccess();
        accumulatedElapsed = TimeSpan.Zero;
        state = GameClockState.Stopped;
    }

    /// <summary>
    /// Restores elapsed game time and speed, leaving the clock running.
    /// The caller must execute this on the owning game thread.
    /// </summary>
    public void Restore(TimeSpan elapsed, double multiplier)
    {
        VerifyAccess();
        if (elapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsed), "Elapsed game time cannot be negative.");
        if (!double.IsFinite(multiplier) || multiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(multiplier), "The speed multiplier must be finite and non-negative.");

        accumulatedElapsed = elapsed;
        speedMultiplier = multiplier;
        startedAtTimestamp = timeProvider.GetTimestamp();
        state = GameClockState.Running;
    }

    private void CommitElapsedTime()
    {
        if (state != GameClockState.Running)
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
