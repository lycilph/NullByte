namespace NullByte.Core.Time;

/// <summary>
/// Accumulates elapsed time and reports how many fixed simulation steps are ready.
/// </summary>
/// <remarks>
/// Complete steps remain available until explicitly consumed. This allows the game loop
/// to limit work per update without discarding elapsed simulation time. The fractional
/// remainder is retained automatically.
/// </remarks>
public sealed class FixedTimestepAccumulator
{
    private long accumulatedTicks;

    public FixedTimestepAccumulator(TimeSpan fixedStep)
    {
        if (fixedStep <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(fixedStep), "The fixed step must be positive.");
        }

        FixedStep = fixedStep;
    }

    public TimeSpan FixedStep { get; }

    public long AvailableSteps => accumulatedTicks / FixedStep.Ticks;

    public TimeSpan Remainder => TimeSpan.FromTicks(accumulatedTicks % FixedStep.Ticks);

    /// <summary>
    /// Adds elapsed game time and returns the total number of complete fixed steps available.
    /// </summary>
    public long AddElapsed(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed), "Elapsed time cannot be negative.");
        }

        accumulatedTicks = checked(accumulatedTicks + elapsed.Ticks);
        return AvailableSteps;
    }

    /// <summary>
    /// Consumes the requested number of complete steps, preserving any unconsumed backlog.
    /// </summary>
    public void ConsumeSteps(long steps)
    {
        if (steps < 0 || steps > AvailableSteps)
        {
            throw new ArgumentOutOfRangeException(nameof(steps), "The number of steps must be available to consume.");
        }

        accumulatedTicks -= checked(steps * FixedStep.Ticks);
    }

    public void Reset()
    {
        accumulatedTicks = 0;
    }
}
