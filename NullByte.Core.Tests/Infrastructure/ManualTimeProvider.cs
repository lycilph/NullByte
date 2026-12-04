namespace NullByte.Core.Tests.Infrastructure;

/// <summary>
/// A manually advanced monotonic time provider for deterministic tests.
/// </summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private long timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref timestamp);

    public void Advance(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }

        while (true)
        {
            var current = Interlocked.Read(ref timestamp);
            var updated = checked(current + elapsed.Ticks);
            if (Interlocked.CompareExchange(ref timestamp, updated, current) == current)
            {
                return;
            }
        }
    }
}
