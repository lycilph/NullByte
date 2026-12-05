using Microsoft.Extensions.Logging;
using NullByte.Core.Simulation;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Time;

namespace NullByte.Core.Tests;

public sealed class FixedStepSimulationTests
{
    [Fact]
    public void Update_BacklogExceedsPerUpdateLimit_PreservesStepsForLaterUpdates()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var executedSteps = new List<TimeSpan>();
        var logger = new TestLogger<FixedStepSimulation>();
        var loop = CreateLoop(clock, timeProvider, executedSteps, maxStepsPerUpdate: 2, logger: logger);
        clock.Start();
        loop.Update();

        timeProvider.Advance(TimeSpan.FromMilliseconds(250));

        Assert.Equal(2, loop.Update());
        Assert.Equal(2, loop.Update());
        Assert.Equal(1, loop.Update());
        Assert.Equal(0, loop.Update());
        Assert.Equal(5, executedSteps.Count);
        Assert.All(executedSteps, step => Assert.Equal(TimeSpan.FromMilliseconds(50), step));
        Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Information);
    }

    [Fact]
    public void Update_ProcessingExceedsSchedulerInterval_LogsOverrunAndRecovery()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var logger = new TestLogger<FixedStepSimulation>();
        var simulateSlowUpdate = true;
        var loop = new FixedStepSimulation(
            clock,
            new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
            _ =>
            {
                if (simulateSlowUpdate)
                {
                    timeProvider.Advance(TimeSpan.FromMilliseconds(20));
                    simulateSlowUpdate = false;
                }
            },
            timeProvider,
            updateInterval: TimeSpan.FromMilliseconds(16),
            logger: logger);
        clock.Start();
        loop.Update();
        timeProvider.Advance(TimeSpan.FromMilliseconds(50));

        Assert.Equal(1, loop.Update());
        Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("20", logger.Entries.Single(entry => entry.Level == LogLevel.Warning).Message);

        Assert.Equal(0, loop.Update());
        Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Information);
    }

    [Fact]
    public void Update_WhilePaused_DoesNotAccumulatePausedTimeOrDiscardExistingBacklog()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var executedSteps = new List<TimeSpan>();
        var loop = CreateLoop(clock, timeProvider, executedSteps, maxStepsPerUpdate: 2);
        clock.Start();
        loop.Update();

        timeProvider.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal(2, loop.Update());

        clock.Pause();
        timeProvider.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(0, loop.Update());

        clock.Resume();

        Assert.Equal(2, loop.Update());
        Assert.Equal(1, loop.Update());
        Assert.Equal(5, executedSteps.Count);

        timeProvider.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(1, loop.Update());
        Assert.Equal(6, executedSteps.Count);
    }

    [Fact]
    public void Update_NewClockInterval_DoesNotCarryBacklogIntoNewSession()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var executedSteps = new List<TimeSpan>();
        var loop = CreateLoop(clock, timeProvider, executedSteps, maxStepsPerUpdate: 2);
        clock.Start();
        loop.Update();

        timeProvider.Advance(TimeSpan.FromMilliseconds(250));
        Assert.Equal(2, loop.Update());

        clock.Stop();
        clock.Start();

        Assert.Equal(0, loop.Update());
        Assert.Equal(2, executedSteps.Count);

        timeProvider.Advance(TimeSpan.FromMilliseconds(50));

        Assert.Equal(1, loop.Update());
        Assert.Equal(3, executedSteps.Count);
    }

    [Fact]
    public void Update_SimulationThrows_DoesNotConsumeFailedStepAndLogsError()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var logger = new TestLogger<FixedStepSimulation>();
        var shouldThrow = true;
        var executedSteps = new List<TimeSpan>();
        var loop = new FixedStepSimulation(
            clock,
            new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
            step =>
            {
                if (shouldThrow)
                {
                    throw new InvalidOperationException("Simulation failed.");
                }

                executedSteps.Add(step);
            },
            logger: logger);
        clock.Start();
        loop.Update();
        timeProvider.Advance(TimeSpan.FromMilliseconds(50));

        Assert.Throws<InvalidOperationException>(() => loop.Update());

        Assert.Single(logger.Entries, entry => entry.Level == LogLevel.Error);
        Assert.IsType<InvalidOperationException>(logger.Entries.Single(entry => entry.Level == LogLevel.Error).Exception);

        shouldThrow = false;

        Assert.Equal(1, loop.Update());
        Assert.Single(executedSteps);
    }

    [Fact]
    public void Update_AdvancesSchedulerOnlyForSuccessfullyProcessedSteps()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var scheduler = new GameScheduler(() => { });
        var stepsAttempted = 0;
        var loop = new FixedStepSimulation(
            clock,
            new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
            _ =>
            {
                stepsAttempted++;
                if (stepsAttempted == 2)
                    throw new InvalidOperationException("The second simulation step failed.");
            },
            timeProvider,
            onStepProcessed: scheduler.Advance);
        clock.Start();
        loop.Update();
        timeProvider.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Throws<InvalidOperationException>(() => loop.Update());

        Assert.Equal(2, stepsAttempted);
        Assert.Equal(TimeSpan.FromMilliseconds(50), scheduler.ProcessedGameTime);
    }

    [Fact]
    public void ResetTimeBaseline_DiscardsOldBacklogAndAlignsWithRestoredClock()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var scheduler = new GameScheduler(() => { });
        var loop = new FixedStepSimulation(
            clock,
            new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
            scheduler.Advance,
            timeProvider);
        clock.Start();
        loop.Update();
        timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(5, loop.Update());
        Assert.Equal(TimeSpan.FromMilliseconds(250), scheduler.ProcessedGameTime);

        clock.Restore(TimeSpan.FromSeconds(30), 1);
        loop.ResetTimeBaseline();
        scheduler.Restore(TimeSpan.FromSeconds(30));
        timeProvider.Advance(TimeSpan.FromMilliseconds(50));

        Assert.Equal(1, loop.Update());
        Assert.Equal(TimeSpan.FromMilliseconds(30050), scheduler.ProcessedGameTime);
    }

    [Fact]
    public void Update_ClockIsNotRunning_DoesNotAdvanceSimulation()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var executedSteps = new List<TimeSpan>();
        var loop = CreateLoop(clock, timeProvider, executedSteps);

        Assert.Equal(0, loop.Update());
        Assert.Empty(executedSteps);
    }

    [Fact]
    public void Construct_NonPositiveUpdateInterval_ThrowsArgumentOutOfRangeException()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FixedStepSimulation(
                clock,
                new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
                _ => { },
                updateInterval: TimeSpan.Zero));
    }

    [Fact]
    public void Construct_NonPositiveMaximumSteps_ThrowsArgumentOutOfRangeException()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FixedStepSimulation(
                clock,
                new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
                _ => { },
                maxStepsPerUpdate: 0));
    }

    private static FixedStepSimulation CreateLoop(
        GameClock clock,
        TimeProvider timeProvider,
        List<TimeSpan> executedSteps,
        int maxStepsPerUpdate = 5,
        TestLogger<FixedStepSimulation>? logger = null) =>
        new(
            clock,
            new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
            executedSteps.Add,
            timeProvider,
            maxStepsPerUpdate: maxStepsPerUpdate,
            logger: logger);
}
