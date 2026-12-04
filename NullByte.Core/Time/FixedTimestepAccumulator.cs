namespace NullByte.Core.Time;

/// <summary>
/// Accumulates elapsed time and reports how many fixed simulation steps are ready.
/// </summary>
/// <remarks>
/// The caller is responsible for executing the returned number of simulation steps,
/// each using <see cref="FixedStep"/>. Any fractional remainder is retained for the
/// next update.
/// </remarks>
public sealed class FixedTimestepAccumulator
{
    public FixedTimestepAccumulator(TimeSpan fixedStep)
    {
        if (fixedStep <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(fixedStep), "The fixed step must be positive.");
        }

        FixedStep = fixedStep;
    }

    public TimeSpan FixedStep { get; }

    public TimeSpan Remainder { get; private set; }

    /// <summary>
    /// Adds elapsed game time and returns the number of complete fixed steps now available.
    /// </summary>
    public long AddElapsed(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed), "Elapsed time cannot be negative.");
        }

        var accumulatedTicks = checked(Remainder.Ticks + elapsed.Ticks);
        var stepTicks = FixedStep.Ticks;
        var availableSteps = accumulatedTicks / stepTicks;

        Remainder = TimeSpan.FromTicks(accumulatedTicks % stepTicks);

        return availableSteps;
    }

    public void Reset()
    {
        Remainder = TimeSpan.Zero;
    }
}
