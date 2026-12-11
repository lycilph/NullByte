using Microsoft.Extensions.Logging;
using NullByte.Core.GameRuntime.Time;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Summarizes how well the owner loop keeps up with the game clock, at most once per reporting
/// interval, as a single log message: trace while the loop is idle or healthy, warning when it is
/// behind or overloaded.
/// </summary>
/// <remarks>
/// <para>
/// All members are called from the game-owner thread only, so there is no synchronization. Per
/// iteration the monitor costs a few timestamp reads; the clock is read, and a message written,
/// once per interval, and only when the message's level is enabled for the logger at that moment.
/// </para>
/// <para>
/// The metrics are deliberately few. <c>Steps</c> compares the fixed steps that were simulated
/// with the steps that fell due (game time that arrived, scaled by the game speed). <c>Step time</c>
/// is the owner-thread cost of one step including publication, compared with the step duration it
/// has to fit in. <c>Busy</c> is the share of real time spent working rather than waiting.
/// <c>Saturated iterations</c> count iterations that stopped at the step cap with a step still due,
/// and <c>discarded</c> is game time dropped because the backlog limit was reached.
/// </para>
/// </remarks>
internal sealed partial class GameLoopHealthMonitor
{
    /// <summary>The share of real time spent working at or above which the loop is reported as behind.</summary>
    internal const double BusyThreshold = 0.8;

    private readonly ILogger logger;
    private readonly GameClock clock;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan stepDuration;
    private readonly TimeSpan interval;
    private readonly int mailboxCapacity;

    private long windowStartTimestamp;
    private long windowStartTick;
    private TimeSpan windowStartSimulated;
    private TimeSpan windowStartAccumulated;
    private TimeSpan windowStartDiscarded;

    private TimeSpan busyTime;
    private TimeSpan stepTimeTotal;
    private TimeSpan stepTimeMax;
    private int timedSteps;
    private int saturatedIterations;
    private int mailboxPeak;

    public GameLoopHealthMonitor(
        ILogger logger,
        GameClock clock,
        TimeProvider timeProvider,
        TimeSpan stepDuration,
        TimeSpan interval,
        int mailboxCapacity)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(stepDuration, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(mailboxCapacity);

        this.logger = logger;
        this.clock = clock;
        this.timeProvider = timeProvider;
        this.stepDuration = stepDuration;
        this.interval = interval;
        this.mailboxCapacity = mailboxCapacity;

        StartWindow(timeProvider.GetTimestamp());
    }

    /// <summary>Marks the start of one owner-loop iteration (before the mailbox is drained).</summary>
    public long BeginIteration(int mailboxDepth)
    {
        if (mailboxDepth > mailboxPeak)
            mailboxPeak = mailboxDepth;

        return timeProvider.GetTimestamp();
    }

    /// <summary>
    /// Marks the end of the iteration's work, before the loop waits again, and reports when the
    /// interval has elapsed.
    /// </summary>
    /// <param name="iterationStart">The value returned by <see cref="BeginIteration"/>.</param>
    /// <param name="stepStillDue">
    /// Whether a complete step is still waiting after the iteration, which only happens when the
    /// per-iteration step cap was reached.
    /// </param>
    public void EndIteration(long iterationStart, bool stepStillDue)
    {
        var now = timeProvider.GetTimestamp();
        busyTime += timeProvider.GetElapsedTime(iterationStart, now);
        if (stepStillDue)
            saturatedIterations++;

        var windowLength = timeProvider.GetElapsedTime(windowStartTimestamp, now);
        if (windowLength >= interval)
            Report(windowLength, now);
    }

    /// <summary>Marks the start of one simulation step, including the publication that follows it.</summary>
    public long BeginStep() => timeProvider.GetTimestamp();

    /// <summary>Marks the end of a simulation step and its publication.</summary>
    public void EndStep(long stepStart)
    {
        var elapsed = timeProvider.GetElapsedTime(stepStart, timeProvider.GetTimestamp());
        stepTimeTotal += elapsed;
        if (elapsed > stepTimeMax)
            stepTimeMax = elapsed;
        timedSteps++;
    }

    private void Report(TimeSpan windowLength, long now)
    {
        var steps = clock.SimulationTick - windowStartTick;
        var simulated = clock.SimulationTime - windowStartSimulated;
        var accumulated = clock.AccumulatedTime - windowStartAccumulated;
        var discarded = clock.DiscardedTime - windowStartDiscarded;

        // Game time that arrived in the window, whether it was simulated, is still waiting, or was dropped.
        var stepsDue = (simulated + accumulated + discarded) / stepDuration;
        var busyRatio = busyTime / windowLength;
        var status = Classify(steps, stepsDue, discarded, busyRatio);

        // Logging must never be able to fault the game-state owner thread.
        try
        {
            var level = status is GameLoopStatus.Behind or GameLoopStatus.Overloaded
                ? LogLevel.Warning
                : LogLevel.Trace;

            if (logger.IsEnabled(level))
            {
                LogHealth(
                    logger,
                    level,
                    status,
                    steps,
                    stepsDue,
                    timedSteps == 0 ? 0 : stepTimeTotal.TotalMilliseconds / timedSteps,
                    stepTimeMax.TotalMilliseconds,
                    stepDuration.TotalMilliseconds,
                    busyRatio * 100,
                    saturatedIterations,
                    discarded.TotalMilliseconds,
                    mailboxPeak,
                    mailboxCapacity,
                    windowLength.TotalMilliseconds);
            }
        }
        catch
        {
            // A diagnostics sink must not take the game down.
        }

        StartWindow(now);
    }

    private GameLoopStatus Classify(long steps, double stepsDue, TimeSpan discarded, double busyRatio)
    {
        // Dropped game time is the one unambiguous sign that the simulation is not keeping up.
        if (discarded > TimeSpan.Zero)
            return GameLoopStatus.Overloaded;

        // Paused, stopped or at speed zero: no game time arrived and no step ran.
        if (steps == 0 && stepsDue < 1)
            return GameLoopStatus.Idle;

        if (saturatedIterations > 0 || busyRatio >= BusyThreshold)
            return GameLoopStatus.Behind;

        return GameLoopStatus.Healthy;
    }

    private void StartWindow(long timestamp)
    {
        windowStartTimestamp = timestamp;
        windowStartTick = clock.SimulationTick;
        windowStartSimulated = clock.SimulationTime;
        windowStartAccumulated = clock.AccumulatedTime;
        windowStartDiscarded = clock.DiscardedTime;

        busyTime = TimeSpan.Zero;
        stepTimeTotal = TimeSpan.Zero;
        stepTimeMax = TimeSpan.Zero;
        timedSteps = 0;
        saturatedIterations = 0;
        mailboxPeak = 0;
    }

    [LoggerMessage(
        EventId = 1,
        Message = "Game loop health: {Status}. Steps {Steps}/{StepsDue:F0}, step time avg {AverageStepMs:F2} ms / max {MaxStepMs:F2} ms (budget {StepBudgetMs:F0} ms), busy {BusyPercent:F0}%, saturated iterations {SaturatedIterations}, discarded game time {DiscardedMs:F0} ms, mailbox peak {MailboxPeak}/{MailboxCapacity}, window {WindowMs:F0} ms")]
    private static partial void LogHealth(
        ILogger logger,
        LogLevel level,
        GameLoopStatus status,
        long steps,
        double stepsDue,
        double averageStepMs,
        double maxStepMs,
        double stepBudgetMs,
        double busyPercent,
        int saturatedIterations,
        double discardedMs,
        int mailboxPeak,
        int mailboxCapacity,
        double windowMs);
}

/// <summary>How well the owner loop kept up with the game clock during one reporting window.</summary>
internal enum GameLoopStatus
{
    /// <summary>No game time arrived and no step ran (paused, stopped or speed zero).</summary>
    Idle,

    /// <summary>Every step that fell due was simulated, with headroom.</summary>
    Healthy,

    /// <summary>Everything was simulated, but the loop hit its step cap or spent most of its time working.</summary>
    Behind,

    /// <summary>Game time was dropped because the backlog limit was reached.</summary>
    Overloaded
}
