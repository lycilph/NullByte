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

    public GameClock(TimeProvider? timeProvider = null)
    {
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public GameClockState State { get; private set; } = GameClockState.Stopped;

    public TimeSpan Elapsed =>
        State == GameClockState.Running
            ? accumulatedElapsed + timeProvider.GetElapsedTime(startedAtTimestamp)
            : accumulatedElapsed;

    /// <summary>
    /// Starts a new game clock, resetting elapsed game time to zero.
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

        accumulatedElapsed = Elapsed;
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
            accumulatedElapsed = Elapsed;
        }

        State = GameClockState.Stopped;
    }

    /// <summary>
    /// Resets the clock to zero and leaves it stopped.
    /// </summary>
    public void Reset()
    {
        accumulatedElapsed = TimeSpan.Zero;
        State = GameClockState.Stopped;
    }
}
