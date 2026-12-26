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
    ImmutableDictionary<string, double>? ExperienceGained = null)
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
        ActivityComparisons.SkillsEqual(ExperienceGained, other.ExperienceGained);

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
        return hash.ToHashCode();
    }
}
