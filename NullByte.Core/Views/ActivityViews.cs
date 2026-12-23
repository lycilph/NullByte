using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record ActivityCatalogView(
    ImmutableArray<FacilityView> Facilities,
    ImmutableArray<CourseView> Courses,
    ImmutableArray<CompanyView> Companies,
    ImmutableArray<CrimeView> Crimes);

public sealed record FacilityView(
    string Id,
    string Name,
    double ExperienceMultiplier,
    decimal CostMultiplier);

public sealed record CourseView(
    string Id,
    string Name,
    decimal CostPerSecond,
    ImmutableArray<string> AllowedFacilityIds,
    ImmutableArray<CourseOfferView> Offers);

public sealed record CourseOfferView(
    string FacilityId,
    decimal CostPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond);

public sealed record CrimeView(
    string Id,
    string Name,
    string Description,
    TimeSpan Duration,
    double SuccessChance,
    decimal MoneyReward,
    ImmutableDictionary<string, double> SuccessExperience,
    ImmutableDictionary<string, double> FailureExperience);

public sealed record ActivityView(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    ImmutableDictionary<string, double> ExperienceGained,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    double FactionReputationGained = 0d,
    string CompanyId = "",
    string RankId = "",
    string CrimeId = "",
    decimal MoneyEarned = 0m,
    double CompanyReputationGained = 0d)
{
    public bool Equals(ActivityView? other) =>
        other is not null &&
        Kind == other.Kind &&
        CourseId == other.CourseId &&
        FacilityId == other.FacilityId &&
        Mode == other.Mode &&
        Elapsed == other.Elapsed &&
        MoneySpent == other.MoneySpent &&
        ExperienceGained.Count == other.ExperienceGained.Count &&
        ExperienceGained.All(pair =>
            other.ExperienceGained.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value)) &&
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
}
