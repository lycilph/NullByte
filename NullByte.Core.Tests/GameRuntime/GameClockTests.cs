using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameClockTests
{

    [Fact]
    public void Constructor_DefaultsToNormalSpeedAndRunningState()
    {
        var clock = new GameClock(new ManualTimeProvider());

        Assert.Equal(1.0, clock.SpeedMultiplier);
        Assert.Equal(GameClockState.Running, clock.State);
        Assert.Equal(0, clock.SimulationTick);
    }

    [Fact]
    public void Start_AfterStop_ExcludesStoppedDuration()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);

        timeProvider.Advance(TimeSpan.FromMilliseconds(50));
        clock.Stop();
        timeProvider.Advance(TimeSpan.FromSeconds(2));
        clock.Start();
        timeProvider.Advance(TimeSpan.FromMilliseconds(50));

        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromMilliseconds(100), clock.AccumulatedTime);
    }

    [Fact]
    public void AccumulateElapsedTime_RunningClock_UsesMonotonicElapsedTimeAndRetainsRemainder()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);

        timeProvider.Advance(TimeSpan.FromMilliseconds(125));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromMilliseconds(125), clock.AccumulatedTime);

        clock.CompleteStep(TimeSpan.FromMilliseconds(50));

        Assert.Equal(TimeSpan.FromMilliseconds(50), clock.SimulationTime);
        Assert.Equal(1, clock.SimulationTick);
        Assert.Equal(TimeSpan.FromMilliseconds(75), clock.AccumulatedTime);
    }

    [Fact]
    public void CompleteStep_MultipleSteps_IncrementsSimulationTickForEachCompletedStep()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        timeProvider.Advance(TimeSpan.FromMilliseconds(150));
        clock.AccumulateElapsedTime();

        clock.CompleteStep(TimeSpan.FromMilliseconds(50));
        clock.CompleteStep(TimeSpan.FromMilliseconds(50));
        clock.CompleteStep(TimeSpan.FromMilliseconds(50));

        Assert.Equal(3, clock.SimulationTick);
        Assert.Equal(TimeSpan.FromMilliseconds(150), clock.SimulationTime);
    }

    [Fact]
    public void AccumulateElapsedTime_PausedClock_ExcludesPausedDuration()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);

        timeProvider.Advance(TimeSpan.FromMilliseconds(30));
        clock.Pause();
        timeProvider.Advance(TimeSpan.FromSeconds(5));
        clock.Resume();
        timeProvider.Advance(TimeSpan.FromMilliseconds(20));

        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromMilliseconds(50), clock.AccumulatedTime);
        Assert.Equal(GameClockState.Running, clock.State);
    }

    [Fact]
    public void HasAvailableStep_PausedClock_RetainsBacklogUntilResumed()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        timeProvider.Advance(TimeSpan.FromMilliseconds(100));
        clock.AccumulateElapsedTime();

        clock.Pause();

        Assert.False(clock.HasAvailableStep(TimeSpan.FromMilliseconds(50)));
        Assert.Equal(TimeSpan.FromMilliseconds(100), clock.AccumulatedTime);

        clock.Resume();

        Assert.True(clock.HasAvailableStep(TimeSpan.FromMilliseconds(50)));
    }

    [Fact]
    public void SetSpeedMultiplier_ChangesRateProspectively()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);

        timeProvider.Advance(TimeSpan.FromMilliseconds(100));
        clock.SetSpeedMultiplier(2);
        timeProvider.Advance(TimeSpan.FromMilliseconds(50));

        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromMilliseconds(200), clock.AccumulatedTime);
        Assert.Equal(2.0, clock.SpeedMultiplier);
    }

    [Fact]
    public void AccumulateElapsedTime_ZeroSpeed_DoesNotAdvanceGameTime()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        clock.SetSpeedMultiplier(0);

        timeProvider.Advance(TimeSpan.FromSeconds(10));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.Zero, clock.AccumulatedTime);
    }


    [Fact]
    public void Constructor_RestoresSimulationProgressAndSpeed()
    {
        var timeProvider = new ManualTimeProvider();
        var restoreState = new GameClockRestoreState(
            TimeSpan.FromSeconds(12),
            TimeSpan.FromMilliseconds(25),
            240,
            4);

        var clock = new GameClock(timeProvider, restoreState);

        Assert.Equal(TimeSpan.FromSeconds(12), clock.SimulationTime);
        Assert.Equal(TimeSpan.FromMilliseconds(25), clock.AccumulatedTime);
        Assert.Equal(240, clock.SimulationTick);
        Assert.Equal(4, clock.SpeedMultiplier);
        Assert.Equal(GameClockState.Running, clock.State);
    }

    [Fact]
    public void Constructor_RestoredClock_DoesNotIncludeTimeBeforeConstruction()
    {
        var timeProvider = new ManualTimeProvider();
        timeProvider.Advance(TimeSpan.FromSeconds(30));
        var clock = new GameClock(timeProvider, new GameClockRestoreState(
            TimeSpan.FromSeconds(12),
            TimeSpan.Zero,
            240,
            1));

        timeProvider.Advance(TimeSpan.FromMilliseconds(50));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromMilliseconds(50), clock.AccumulatedTime);
    }

    [Theory]
    [InlineData(-1, 0, 0, 1)]
    [InlineData(0, -1, 0, 1)]
    [InlineData(0, 0, -1, 1)]
    [InlineData(0, 0, 0, -1)]
    [InlineData(0, 0, 0, double.NaN)]
    [InlineData(0, 0, 0, double.PositiveInfinity)]
    public void RestoreState_InvalidValues_ThrowsArgumentOutOfRangeException(
        int simulationSeconds,
        int accumulatedMilliseconds,
        long simulationTick,
        double speedMultiplier)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameClockRestoreState(
            TimeSpan.FromSeconds(simulationSeconds),
            TimeSpan.FromMilliseconds(accumulatedMilliseconds),
            simulationTick,
            speedMultiplier));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void SetSpeedMultiplier_InvalidValue_ThrowsArgumentOutOfRangeException(double multiplier)
    {
        var clock = new GameClock(new ManualTimeProvider());

        Assert.Throws<ArgumentOutOfRangeException>(() => clock.SetSpeedMultiplier(multiplier));
    }

    [Fact]
    public void AccumulateElapsedTime_WhenBacklogReachesLimit_DiscardsTheExcess()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider, null, TimeSpan.FromSeconds(1));

        timeProvider.Advance(TimeSpan.FromSeconds(10));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromSeconds(1), clock.AccumulatedTime);
        Assert.Equal(TimeSpan.FromSeconds(9), clock.DiscardedTime);
    }

    [Fact]
    public void AccumulateElapsedTime_ScaledSpeed_LimitsScaledGameTime()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider, null, TimeSpan.FromSeconds(1));
        clock.SetSpeedMultiplier(4);

        timeProvider.Advance(TimeSpan.FromSeconds(1));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromSeconds(1), clock.AccumulatedTime);
        Assert.Equal(TimeSpan.FromSeconds(3), clock.DiscardedTime);
    }

    [Fact]
    public void AccumulateElapsedTime_AfterStepsAreConsumed_AcceptsTimeUpToTheLimitAgain()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider, null, TimeSpan.FromSeconds(1));
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        clock.AccumulateElapsedTime();
        clock.CompleteStep(TimeSpan.FromMilliseconds(50));

        timeProvider.Advance(TimeSpan.FromMilliseconds(100));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromSeconds(1), clock.AccumulatedTime);
        Assert.Equal(TimeSpan.FromMilliseconds(50), clock.DiscardedTime);
    }

    [Fact]
    public void AccumulateElapsedTime_RestoredBacklogAboveLimit_IsTrimmedToTheLimit()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(
            timeProvider,
            new GameClockRestoreState(TimeSpan.Zero, TimeSpan.FromMinutes(1), 0, 1),
            TimeSpan.FromSeconds(1));

        Assert.Equal(TimeSpan.FromMinutes(1), clock.AccumulatedTime);

        timeProvider.Advance(TimeSpan.FromMilliseconds(50));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromSeconds(1), clock.AccumulatedTime);
        Assert.Equal(TimeSpan.FromSeconds(59) + TimeSpan.FromMilliseconds(50), clock.DiscardedTime);
    }

    [Fact]
    public void AccumulateElapsedTime_WithoutLimit_KeepsAllElapsedTime()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);

        timeProvider.Advance(TimeSpan.FromHours(1));
        clock.AccumulateElapsedTime();

        Assert.Equal(TimeSpan.FromHours(1), clock.AccumulatedTime);
        Assert.Equal(TimeSpan.Zero, clock.DiscardedTime);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_NonPositiveAccumulatedTimeLimit_ThrowsArgumentOutOfRangeException(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new GameClock(new ManualTimeProvider(), null, TimeSpan.FromSeconds(seconds)));
    }
}
