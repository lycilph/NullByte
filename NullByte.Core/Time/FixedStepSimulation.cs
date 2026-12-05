using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace NullByte.Core.Time;

/// <summary>
/// Advances the simulation in fixed-duration steps using elapsed game time.
/// </summary>
/// <remarks>
/// Updates are sequential and must be called by the owning game thread. The simulation callback is synchronous and must not access
/// presentation objects. Complete steps beyond <see cref="MaxStepsPerUpdate"/> remain
/// queued in the accumulator and are processed by later updates.
/// </remarks>
public sealed class FixedStepSimulation
{
    /// <summary>
    /// Gets the initial simulation step duration (20 updates per game-time second).
    /// </summary>
    public static TimeSpan DefaultFixedStep { get; } = TimeSpan.FromMilliseconds(50);

    private readonly GameClock clock;
    private readonly FixedTimestepAccumulator accumulator;
    private readonly Action<TimeSpan> advanceSimulation;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan updateInterval;
    private readonly ILogger<FixedStepSimulation> logger;
    private readonly Action<TimeSpan>? onStepProcessed;
    private TimeSpan lastObservedElapsed;
    private bool hasObservedElapsed;
    private bool isDegraded;
    private int isUpdating;

    public FixedStepSimulation(
        GameClock clock,
        FixedTimestepAccumulator accumulator,
        Action<TimeSpan> advanceSimulation,
        TimeProvider? timeProvider = null,
        TimeSpan? updateInterval = null,
        int maxStepsPerUpdate = 5,
        ILogger<FixedStepSimulation>? logger = null,
        Action<TimeSpan>? onStepProcessed = null)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(accumulator);
        ArgumentNullException.ThrowIfNull(advanceSimulation);

        var interval = updateInterval ?? TimeSpan.FromMilliseconds(16);
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(updateInterval), "The update interval must be positive.");
        }

        if (maxStepsPerUpdate <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxStepsPerUpdate), "The maximum steps per update must be positive.");
        }

        this.clock = clock;
        this.accumulator = accumulator;
        this.advanceSimulation = advanceSimulation;
        this.timeProvider = timeProvider ?? TimeProvider.System;
        this.updateInterval = interval;
        this.logger = logger ?? NullLogger<FixedStepSimulation>.Instance;
        this.onStepProcessed = onStepProcessed;
        MaxStepsPerUpdate = maxStepsPerUpdate;
    }

    public int MaxStepsPerUpdate { get; }

    /// <summary>
    /// Processes one fixed-step update. Calls must be serialized by the owning game thread.
    /// </summary>
    /// <returns>The number of simulation steps executed during this update.</returns>
    public int Update() => ProcessUpdate();

    private int ProcessUpdate()
    {
        if (Interlocked.CompareExchange(ref isUpdating, 1, 0) != 0)
        {
            throw new InvalidOperationException("Game loop updates must not run concurrently.");
        }

        var updateStartedAt = timeProvider.GetTimestamp();
        var stepsExecuted = 0;

        try
        {
            if (clock.State != GameClockState.Running)
            {
                return 0;
            }

            var elapsed = clock.Elapsed;
            if (!hasObservedElapsed)
            {
                lastObservedElapsed = elapsed;
                hasObservedElapsed = true;
                return 0;
            }

            if (elapsed < lastObservedElapsed)
            {
                // A new clock interval has started. Do not carry backlog into the new session.
                accumulator.Reset();
                lastObservedElapsed = elapsed;
                return 0;
            }

            accumulator.AddElapsed(elapsed - lastObservedElapsed);
            lastObservedElapsed = elapsed;

            var stepsToRun = (int)Math.Min(accumulator.AvailableSteps, MaxStepsPerUpdate);
            for (var step = 0; step < stepsToRun; step++)
            {
                // Consume only after successful simulation so a failure does not discard this step.
                advanceSimulation(accumulator.FixedStep);
                accumulator.ConsumeSteps(1);
                onStepProcessed?.Invoke(accumulator.FixedStep);
                stepsExecuted++;
            }

            var updateDuration = timeProvider.GetElapsedTime(updateStartedAt);
            ReportUpdateHealth(stepsExecuted, updateDuration);
            return stepsExecuted;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Game loop update failed after executing {StepsExecuted} steps. {PendingSteps} complete steps remain pending.",
                stepsExecuted,
                accumulator.AvailableSteps);
            throw;
        }
        finally
        {
            Volatile.Write(ref isUpdating, 0);
        }
    }

    /// <summary>
    /// Clears accumulated backlog and aligns the elapsed-time baseline with the current clock.
    /// Call on the owning game thread when a session is reset or restored.
    /// </summary>
    internal void ResetTimeBaseline()
    {
        if (Interlocked.CompareExchange(ref isUpdating, 1, 0) != 0)
            throw new InvalidOperationException("The simulation timeline cannot be reset during an update.");

        try
        {
            accumulator.Reset();
            lastObservedElapsed = clock.Elapsed;
            hasObservedElapsed = true;
            isDegraded = false;
        }
        finally
        {
            Volatile.Write(ref isUpdating, 0);
        }
    }

    private void ReportUpdateHealth(int stepsExecuted, TimeSpan updateDuration)
    {
        var pendingSteps = accumulator.AvailableSteps;
        var hasBacklog = pendingSteps > 0;
        var exceededUpdateBudget = updateDuration > updateInterval;
        var degraded = hasBacklog || exceededUpdateBudget;

        if (degraded && !isDegraded)
        {
            logger.LogWarning(
                "Game loop is falling behind. {PendingSteps} complete steps are pending after executing {StepsExecuted} steps; update processing took {UpdateDurationMs} ms against a {UpdateIntervalMs} ms interval.",
                pendingSteps,
                stepsExecuted,
                updateDuration.TotalMilliseconds,
                updateInterval.TotalMilliseconds);
        }
        else if (!degraded && isDegraded)
        {
            logger.LogInformation(
                "Game loop has recovered and is keeping up. Update processing took {UpdateDurationMs} ms; no complete steps remain pending.",
                updateDuration.TotalMilliseconds);
        }

        isDegraded = degraded;
    }

}
