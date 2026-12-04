namespace NullByte.Core.Tests.Infrastructure;

/// <summary>
/// A manually advanced monotonic time provider for deterministic tests.
/// </summary>
public sealed class ManualTimeProvider : TimeProvider
{
    private long timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => timestamp;

    public void Advance(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }

        timestamp = checked(timestamp + elapsed.Ticks);
    }
}
