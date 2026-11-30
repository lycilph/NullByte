using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;

namespace NullByte.Tools.Balance;

public enum ProgressionStrategy
{
    Course,
    Crime
}

public enum ProgressionStopReason
{
    DurationReached,
    CannotAfford
}

/// <summary>
/// A reproducible activity-only progression scenario. The simulator starts all skills at zero XP.
/// </summary>
public sealed record ProgressionScenario(
    string Name,
    ProgressionStrategy Strategy,
    string ActivityName,
    TimeSpan Duration,
    TimeSpan SampleInterval,
    double InitialMoney = 1_000,
    string? FacilityName = null,
    ActivityMode Mode = ActivityMode.Focused);

public sealed record ProgressionSnapshot(
    TimeSpan Elapsed,
    double Money,
    IReadOnlyDictionary<SkillKind, double> Experience,
    IReadOnlyDictionary<SkillKind, int> Levels,
    int CompletedActions);

public sealed record ProgressionSimulationResult(
    ProgressionScenario Scenario,
    IReadOnlyList<ProgressionSnapshot> Snapshots,
    TimeSpan Elapsed,
    int CompletedActions,
    ProgressionStopReason StopReason)
{
    public ProgressionSnapshot FinalSnapshot => Snapshots[^1];
}
