using Microsoft.Extensions.Logging;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain.Activities;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameLoopHealthMonitorTests
{
    private static readonly TimeSpan step = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan interval = TimeSpan.FromSeconds(5);

    [Fact]
    public void Report_StepsKeepUpWithTheClock_IsHealthy()
    {
        var harness = new Harness();

        // One 50 ms step per iteration: 45 ms waiting plus 5 ms of step work (the first iteration waits 50 ms).
        harness.Time.Advance(step);
        for (var i = 0; i < 100; i++)
        {
            if (i > 0)
                harness.Time.Advance(TimeSpan.FromMilliseconds(45));
            harness.RunIteration(maximumSteps: 4, stepCost: TimeSpan.FromMilliseconds(5));
        }

        var (Level, Message) = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Trace, Level);
        Assert.Contains("Healthy", Message);
        Assert.Contains("Steps 100/100", Message);
    }

    [Fact]
    public void Report_StepCapReachedWithStepStillDue_IsBehind()
    {
        var harness = new Harness();

        harness.Time.Advance(TimeSpan.FromMilliseconds(500));
        harness.RunIteration(maximumSteps: 4, stepCost: TimeSpan.Zero);
        harness.Time.Advance(interval);
        harness.RunIdleIteration();

        var (Level, Message) = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, Level);
        Assert.Contains("Behind", Message);
        Assert.Contains("saturated iterations 1", Message);
    }

    [Fact]
    public void Report_GameTimeDiscarded_IsOverloaded()
    {
        var harness = new Harness(maximumAccumulatedTime: TimeSpan.FromMilliseconds(100));

        harness.Time.Advance(TimeSpan.FromMinutes(10));
        harness.RunIteration(maximumSteps: 4, stepCost: TimeSpan.Zero);

        var (Level, Message) = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, Level);
        Assert.Contains("Overloaded", Message);
    }

    [Fact]
    public void Report_OnlyWarningsEnabled_WritesProblemsButNotHealthyReports()
    {
        var overloaded = new Harness(TimeSpan.FromMilliseconds(100), LogLevel.Warning);
        overloaded.Time.Advance(TimeSpan.FromMinutes(10));
        overloaded.RunIteration(maximumSteps: 4, stepCost: TimeSpan.Zero);
        Assert.Single(overloaded.Logger.Entries);

        var idle = new Harness(minimumLevel: LogLevel.Warning);
        idle.Clock.Pause();
        idle.Time.Advance(interval);
        idle.RunIdleIteration();
        Assert.Empty(idle.Logger.Entries);
    }

    [Fact]
    public void Report_ClockPaused_IsIdle()
    {
        var harness = new Harness();
        harness.Clock.Pause();

        harness.Time.Advance(interval);
        harness.RunIdleIteration();

        var message = Assert.Single(harness.Logger.Entries).Message;
        Assert.Contains("Idle", message);
    }

    [Fact]
    public void Report_WritesAtMostOnePerInterval()
    {
        var harness = new Harness();
        harness.Clock.Pause();

        harness.Time.Advance(interval);
        harness.RunIdleIteration();
        harness.Time.Advance(TimeSpan.FromSeconds(1));
        harness.RunIdleIteration();
        Assert.Single(harness.Logger.Entries);

        harness.Time.Advance(TimeSpan.FromSeconds(4));
        harness.RunIdleIteration();
        Assert.Equal(2, harness.Logger.Entries.Count);
        Assert.All(harness.Logger.Entries, entry => Assert.Equal(LogLevel.Trace, entry.Level));
    }

    [Fact]
    public void Report_TraceDisabled_WritesNothing()
    {
        var harness = new Harness(minimumLevel: LogLevel.Debug);
        harness.Clock.Pause();

        harness.Time.Advance(interval);
        harness.RunIdleIteration();

        Assert.Empty(harness.Logger.Entries);
    }

    [Fact]
    public async Task GameLoop_WithLogger_ReportsHealthAtSeverityMatchingItsStatus()
    {
        var logger = new CapturingLogger();
        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(logger: logger, healthReportInterval: TimeSpan.FromMilliseconds(20)),
            activityCatalog: ActivityCatalog.Empty);

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (logger.Entries.Count == 0)
            await Task.Delay(5, timeout.Token);

        var (Level, Message) = logger.Entries[0];
        Assert.Contains(Level, new[] { LogLevel.Trace, LogLevel.Warning });
        Assert.Contains("Game loop health:", Message);
    }

    private sealed class Harness
    {
        public Harness(TimeSpan? maximumAccumulatedTime = null, LogLevel minimumLevel = LogLevel.Trace)
        {
            Logger = new CapturingLogger(minimumLevel);
            Clock = new GameClock(Time, null, maximumAccumulatedTime ?? TimeSpan.MaxValue);
            Monitor = new GameLoopHealthMonitor(Logger, Clock, Time, step, interval, mailboxCapacity: 256);
        }

        public ManualTimeProvider Time { get; } = new();

        public CapturingLogger Logger { get; }

        public GameClock Clock { get; }

        public GameLoopHealthMonitor Monitor { get; }

        /// <summary>Mirrors one owner-loop iteration: accumulate time, run up to the cap, report.</summary>
        public void RunIteration(int maximumSteps, TimeSpan stepCost)
        {
            var start = Monitor.BeginIteration(mailboxDepth: 0);
            Clock.AccumulateElapsedTime();

            var completed = 0;
            while (completed < maximumSteps && Clock.HasAvailableStep(step))
            {
                var stepStart = Monitor.BeginStep();
                Time.Advance(stepCost);
                Clock.CompleteStep(step);
                Monitor.EndStep(stepStart);
                completed++;
            }

            Monitor.EndIteration(start, Clock.HasAvailableStep(step));
        }

        /// <summary>An iteration that finds nothing to do, such as one while the clock is paused.</summary>
        public void RunIdleIteration()
        {
            var start = Monitor.BeginIteration(mailboxDepth: 0);
            Monitor.EndIteration(start, stepStillDue: false);
        }
    }
}
