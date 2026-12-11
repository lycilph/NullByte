using Microsoft.Extensions.Logging;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Controls command processing and bounded fixed-step simulation work.
/// </summary>
public sealed class GameRuntimeOptions
{
    public GameRuntimeOptions(
        int mailboxCapacity = 256,
        int maximumCommandsPerBatch = 32,
        TimeSpan? fixedStepDuration = null,
        int maximumSimulationStepsPerIteration = 4,
        TimeProvider? timeProvider = null,
        Action<Exception>? commandExceptionObserver = null,
        TimeSpan? maximumAccumulatedTime = null,
        ILogger? logger = null,
        TimeSpan? healthReportInterval = null)
    {
        if (mailboxCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(mailboxCapacity));

        if (maximumCommandsPerBatch <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumCommandsPerBatch));

        var resolvedFixedStepDuration = fixedStepDuration ?? TimeSpan.FromMilliseconds(50);
        if (resolvedFixedStepDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(fixedStepDuration));

        if (maximumSimulationStepsPerIteration <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumSimulationStepsPerIteration));

        // The default must always be usable, so a very long fixed step widens it instead of failing.
        var resolvedMaximumAccumulatedTime = maximumAccumulatedTime
            ?? TimeSpan.FromTicks(Math.Max(DefaultMaximumAccumulatedTime.Ticks, resolvedFixedStepDuration.Ticks * 2));
        if (resolvedMaximumAccumulatedTime < resolvedFixedStepDuration)
            throw new ArgumentOutOfRangeException(
                nameof(maximumAccumulatedTime),
                "The accumulated-time limit must be at least one fixed step.");

        MailboxCapacity = mailboxCapacity;
        MaximumCommandsPerBatch = maximumCommandsPerBatch;
        FixedStepDuration = resolvedFixedStepDuration;
        MaximumSimulationStepsPerIteration = maximumSimulationStepsPerIteration;
        TimeProvider = timeProvider ?? TimeProvider.System;
        CommandExceptionObserver = commandExceptionObserver;
        MaximumAccumulatedTime = resolvedMaximumAccumulatedTime;

        var resolvedHealthReportInterval = healthReportInterval ?? DefaultHealthReportInterval;
        if (resolvedHealthReportInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(healthReportInterval));

        Logger = logger;
        HealthReportInterval = resolvedHealthReportInterval;
    }

    /// <summary>The default limit on game time that may wait for simulation.</summary>
    public static TimeSpan DefaultMaximumAccumulatedTime { get; } = TimeSpan.FromSeconds(5);

    /// <summary>The default real time between game-loop health reports.</summary>
    public static TimeSpan DefaultHealthReportInterval { get; } = TimeSpan.FromSeconds(5);

    public int MailboxCapacity { get; }

    public int MaximumCommandsPerBatch { get; }

    public TimeSpan FixedStepDuration { get; }

    public int MaximumSimulationStepsPerIteration { get; }

    /// <summary>
    /// Gets the most game time that may wait to be simulated. When the simulation falls behind
    /// (a stalled thread, a suspended machine, or a speed it cannot sustain) the excess is
    /// discarded and reported through <see cref="GameClock.DiscardedTime"/> instead of growing
    /// into a backlog that is replayed, and published, step by step.
    /// </summary>
    public TimeSpan MaximumAccumulatedTime { get; }

    /// <summary>
    /// Receives exceptions the runtime survives: thrown by command handlers, the actor policy,
    /// timed-operation callbacks, or the facts processor. A command still completes as failed (or,
    /// for a failing operation follow-up, with its already-applied result); this callback exists
    /// so the cause is not lost. It runs on the game-state owner thread and must not block.
    /// </summary>
    public Action<Exception>? CommandExceptionObserver { get; }

    /// <summary>
    /// Gets the logger that receives the periodic game-loop health report, or null for none.
    /// The report is written at trace level while the loop is idle or healthy and at warning level
    /// when it is behind or overloaded, so it costs nothing beyond a level check when those levels are off.
    /// </summary>
    public ILogger? Logger { get; }

    /// <summary>Gets the real time between game-loop health reports.</summary>
    public TimeSpan HealthReportInterval { get; }

    internal TimeProvider TimeProvider { get; }
}
