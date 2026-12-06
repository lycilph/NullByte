namespace NullByte.Core.Tests.Infrastructure;

/// <summary>
/// A manually advanced monotonic time provider for deterministic clock tests.
/// </summary>
internal sealed class ManualTimeProvider : TimeProvider
{
    private long timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref timestamp);

    public void Advance(TimeSpan duration)
    {
        if (duration < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration));

        Interlocked.Add(ref timestamp, duration.Ticks);
    }
}
