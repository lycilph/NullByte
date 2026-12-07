namespace NullByte.Core.GameRuntime.Time;

/// <summary>
/// Validated clock progress used when constructing a restored game session.
/// Wall-clock timestamps are deliberately not persisted; the monotonic source starts
/// sampling from the moment the restored clock is constructed.
/// </summary>
public sealed record GameClockRestoreState
{
    public GameClockRestoreState(
        TimeSpan simulationTime,
        TimeSpan accumulatedTime,
        long simulationTick,
        double speedMultiplier)
    {
        if (simulationTime < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(simulationTime));
        if (accumulatedTime < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(accumulatedTime));
        if (simulationTick < 0)
            throw new ArgumentOutOfRangeException(nameof(simulationTick));
        if (!double.IsFinite(speedMultiplier) || speedMultiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(speedMultiplier));

        SimulationTime = simulationTime;
        AccumulatedTime = accumulatedTime;
        SimulationTick = simulationTick;
        SpeedMultiplier = speedMultiplier;
    }

    public TimeSpan SimulationTime { get; }

    public TimeSpan AccumulatedTime { get; }

    public long SimulationTick { get; }

    public double SpeedMultiplier { get; }
}
