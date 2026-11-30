using NullByte.Core.Domain;

namespace NullByte.Tools.Balance;

public enum HackingProgressionStrategy
{
    HackOnly,
    HackGrowWeaken
}

public enum HackingProgressionStopReason
{
    DurationReached,
    TargetLocked,
    TargetDepleted
}

/// <summary>Defines the target server state used by an analytical hacking scenario.</summary>
public sealed record HackingTarget(
    string Hostname,
    double MaximumMoney,
    double StartingMoney,
    double BaseDifficulty,
    double MinimumSecurity,
    double StartingSecurity,
    int RequiredHackingLevel,
    double GrowthParameter);

/// <summary>
/// A reproducible single-target hacking scenario. All operations run sequentially
/// with one thread; expected values replace random hack outcomes.
/// </summary>
public sealed record HackingProgressionScenario(
    string Name,
    HackingProgressionStrategy Strategy,
    HackingTarget Target,
    TimeSpan Duration,
    TimeSpan SampleInterval,
    double InitialMoney = 1_000,
    double InitialHackingExperience = 0);

public sealed record HackingProgressionSnapshot(
    TimeSpan Elapsed,
    double PlayerMoney,
    double TargetMoney,
    double TargetSecurity,
    double HackingExperience,
    int HackingLevel,
    int CompletedHacks,
    int CompletedGrows,
    int CompletedWeakens);

public sealed record HackingProgressionResult(
    HackingProgressionScenario Scenario,
    IReadOnlyList<HackingProgressionSnapshot> Snapshots,
    TimeSpan Elapsed,
    HackingProgressionStopReason StopReason)
{
    public HackingProgressionSnapshot FinalSnapshot => Snapshots[^1];
}
