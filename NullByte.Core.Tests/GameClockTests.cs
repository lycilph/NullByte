using NullByte.Core.Time;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class GameClockTests
{
    [Fact]
    public void BoundClock_RejectsAccessFromAnotherThread()
    {
        var clock = new GameClock(new ManualTimeProvider());
        clock.BindToCurrentThread();
        Exception? exception = null;
        var worker = new Thread(() =>
        {
            try { clock.SpeedMultiplier = 2; }
            catch (Exception caught) { exception = caught; }
        });

        worker.Start();
        worker.Join();

        Assert.IsType<InvalidOperationException>(exception);
        Assert.Equal(1.0, clock.SpeedMultiplier);
    }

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
    public void SpeedMultiplier_DefaultsToNormalSpeed()
    {
        var clock = new GameClock(new ManualTimeProvider());

        Assert.Equal(1.0, clock.SpeedMultiplier);
    }

    [Fact]
    public void SpeedMultiplier_ChangesWhileRunning_AppliesNewRateWithoutLosingElapsedTime()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(2));

        clock.SpeedMultiplier = 3.0;
        timeProvider.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(TimeSpan.FromSeconds(8), clock.Elapsed);
        Assert.Equal(GameClockState.Running, clock.State);
    }

    [Fact]
    public void SpeedMultiplier_Zero_FreezesGameTimeWhileClockRemainsRunning()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(2));
        clock.SpeedMultiplier = 0;
        timeProvider.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(TimeSpan.FromSeconds(2), clock.Elapsed);
        Assert.Equal(GameClockState.Running, clock.State);
    }

    [Fact]
    public void SpeedMultiplier_ResumesFromZero_WithoutCountingFrozenInterval()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        clock.SpeedMultiplier = 0;
        timeProvider.Advance(TimeSpan.FromSeconds(10));
        clock.SpeedMultiplier = 2;
        timeProvider.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(TimeSpan.FromSeconds(6), clock.Elapsed);
    }

    [Theory]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void SpeedMultiplier_NegativeOrNonFiniteValue_ThrowsArgumentOutOfRangeException(double value)
    {
        var clock = new GameClock(new ManualTimeProvider());

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SpeedMultiplier = value);
    }

    [Fact]
    public void SpeedMultiplier_ChangesWhilePaused_AppliesAfterResume()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.Start();
        timeProvider.Advance(TimeSpan.FromSeconds(2));
        clock.Pause();
        clock.SpeedMultiplier = 2;
        timeProvider.Advance(TimeSpan.FromSeconds(10));
        clock.Resume();
        timeProvider.Advance(TimeSpan.FromSeconds(3));

        Assert.Equal(TimeSpan.FromSeconds(8), clock.Elapsed);
    }

    [Fact]
    public void Reset_RetainsConfiguredSpeedMultiplier()
    {
        var clock = new GameClock(new ManualTimeProvider())
        {
            SpeedMultiplier = 2.5
        };

        clock.Reset();

        Assert.Equal(2.5, clock.SpeedMultiplier);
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
