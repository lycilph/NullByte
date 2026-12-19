namespace NullByte.Core.Contracts;

public sealed record GameClock(TimeSpan Elapsed, double Speed, bool IsPaused)
{
    public static GameClock Start { get; } = new(TimeSpan.Zero, 1d, false);
}
