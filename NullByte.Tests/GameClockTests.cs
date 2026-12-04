using NullByte.Core.Time;
using NullByte.Tests.Infrastructure;

namespace NullByte.Tests;

public sealed class GameClockTests
{
    [Fact]
    public void Start_StoppedClock_ResetsElapsedTimeAndStartsRunning()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        timeProvider.Advance(TimeSpan.FromSeconds(5));

        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(GameClockState.Running, clock.State);
        Assert.Equal(TimeSpan.FromSeconds(2), clock.Elapsed);
    }

    [Fact]
    public void Pause_RunningClock_FreezesElapsedTime()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(3));

        clock.Pause();
        timeProvider.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(GameClockState.Paused, clock.State);
        Assert.Equal(TimeSpan.FromSeconds(3), clock.Elapsed);
    }

    [Fact]
    public void Resume_PausedClock_ExcludesPausedInterval()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(3));
        clock.Pause();
        timeProvider.Advance(TimeSpan.FromSeconds(10));

        clock.Resume();
        timeProvider.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(GameClockState.Running, clock.State);
        Assert.Equal(TimeSpan.FromSeconds(5), clock.Elapsed);
    }

    [Fact]
    public void Stop_RunningClock_RetainsElapsedTimeAndStopsAdvancing()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(4));

        clock.Stop();
        timeProvider.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(GameClockState.Stopped, clock.State);
        Assert.Equal(TimeSpan.FromSeconds(4), clock.Elapsed);
    }

    [Fact]
    public void Reset_ClockWithElapsedTime_ClearsElapsedTimeAndStops()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(4));

        clock.Reset();

        Assert.Equal(GameClockState.Stopped, clock.State);
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
    }

    [Fact]
    public void Resume_StoppedClock_LeavesClockStopped()
    {
        var clock = new GameClock(new ManualTimeProvider());

        clock.Resume();

        Assert.Equal(GameClockState.Stopped, clock.State);
        Assert.Equal(TimeSpan.Zero, clock.Elapsed);
    }
}
