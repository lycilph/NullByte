
namespace NullByte.Presentation.Tests.Infrastructure;

/// <summary>Deterministic monotonic clock for tests; time only moves when <see cref="Advance"/> is called.</summary>
internal sealed class FakeTimeProvider : TimeProvider
{
    private long timestampTicks;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => Interlocked.Read(ref timestampTicks);

    public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddTicks(Interlocked.Read(ref timestampTicks));

    public void Advance(TimeSpan elapsed)
    {
        if (elapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsed), "Fake time cannot move backwards.");

        Interlocked.Add(ref timestampTicks, elapsed.Ticks);
    }
}
