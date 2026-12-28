using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

public sealed record SnapshotActivity(
    ActivityTarget? Target,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    decimal MoneyEarned = 0m,
    double FactionReputationGained = 0d,
    double CompanyReputationGained = 0d,
    ImmutableDictionary<string, double>? ExperienceGained = null,
    bool Repeat = true,
    int Attempts = 0,
    int Successes = 0)
{
    public bool Equals(SnapshotActivity? other) =>
        other is not null &&
        Target == other.Target &&
        Mode == other.Mode &&
        Elapsed == other.Elapsed &&
        MoneySpent == other.MoneySpent &&
        MoneyEarned == other.MoneyEarned &&
        FactionReputationGained.Equals(other.FactionReputationGained) &&
        CompanyReputationGained.Equals(other.CompanyReputationGained) &&
        ActivityComparisons.SkillsEqual(ExperienceGained, other.ExperienceGained) &&
        Repeat == other.Repeat &&
        Attempts == other.Attempts &&
        Successes == other.Successes;

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Target);
        hash.Add(Mode);
        hash.Add(Elapsed);
        hash.Add(MoneySpent);
        hash.Add(MoneyEarned);
        hash.Add(FactionReputationGained);
        hash.Add(CompanyReputationGained);
        hash.Add(Repeat);
        hash.Add(Attempts);
        hash.Add(Successes);
        return hash.ToHashCode();
    }
}
