using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

public sealed record SnapshotActivity(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    ImmutableDictionary<string, double>? ExperienceGained,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    double FactionReputationGained = 0d,
    string CompanyId = "",
    string RankId = "",
    string CrimeId = "",
    decimal MoneyEarned = 0m,
    double CompanyReputationGained = 0d)
{
    public bool Equals(SnapshotActivity? other) =>
        other is not null &&
        Kind == other.Kind &&
        CourseId == other.CourseId &&
        FacilityId == other.FacilityId &&
        Mode == other.Mode &&
        Elapsed == other.Elapsed &&
        MoneySpent == other.MoneySpent &&
        SkillsEqual(ExperienceGained, other.ExperienceGained) &&
        FactionId == other.FactionId &&
        WorkKind == other.WorkKind &&
        FactionReputationGained.Equals(other.FactionReputationGained) &&
        CompanyId == other.CompanyId &&
        RankId == other.RankId &&
        CrimeId == other.CrimeId &&
        MoneyEarned == other.MoneyEarned &&
        CompanyReputationGained.Equals(other.CompanyReputationGained);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(CourseId);
        hash.Add(FacilityId);
        hash.Add(Mode);
        hash.Add(Elapsed);
        hash.Add(MoneySpent);
        hash.Add(FactionId);
        hash.Add(WorkKind);
        hash.Add(FactionReputationGained);
        return hash.ToHashCode();
    }

    internal static bool SkillsEqual(
        ImmutableDictionary<string, double>? left,
        ImmutableDictionary<string, double>? right)
    {
        if (ReferenceEquals(left, right))
            return true;
        if (left is null || right is null)
            return false;
        return left.Count == right.Count &&
               left.All(pair => right.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value));
    }
}
