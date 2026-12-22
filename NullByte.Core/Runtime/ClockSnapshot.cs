namespace NullByte.Core.Runtime;

public sealed record SnapshotClock(TimeSpan Elapsed, double Speed, bool IsPaused)
{
    internal static void Validate(SnapshotClock? clock)
    {
        if (clock is null)
            throw new ArgumentException("Save snapshot is missing clock state.");
        if (clock.Elapsed < TimeSpan.Zero)
            throw new ArgumentException("Saved elapsed time cannot be negative.");
        if (!double.IsFinite(clock.Speed) || clock.Speed < 0.1 || clock.Speed > 100)
            throw new ArgumentException("Saved simulation speed must be between 0.1 and 100.");
    }
}
