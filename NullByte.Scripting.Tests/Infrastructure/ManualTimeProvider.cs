namespace NullByte.Scripting.Tests.Infrastructure;

/// <summary>
/// A manually advanced monotonic time provider for deterministic game-clock tests.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref timestamp);

    public void Advance(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        Interlocked.Add(ref timestamp, duration.Ticks);
    }
}
