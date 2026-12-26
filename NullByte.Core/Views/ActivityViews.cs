using NullByte.Core.Gameplay.Activities;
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

/// <summary>Content names resolved for the active activity target.</summary>
/// <remarks>
/// Study: <c>Name</c> is the course and <c>Detail</c> is the facility.
/// CompanyWork: <c>Name</c> is the company and <c>Detail</c> is the rank.
/// FactionWork: <c>Name</c> is the faction and <c>Detail</c> is empty.
/// Crime: <c>Name</c> is the crime and <c>Detail</c> is empty.
/// </remarks>
public sealed record ActivityLabelView(string Name, string Detail);

public sealed record ActivityView(
    ActivityTarget Target,
    ActivityLabelView Label,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    decimal MoneyEarned,
    double FactionReputationGained,
    double CompanyReputationGained,
    ImmutableDictionary<string, double> ExperienceGained)
{
    public bool Equals(ActivityView? other) =>
        other is not null &&
        Target == other.Target &&
        Label == other.Label &&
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
        hash.Add(Label);
        hash.Add(Mode);
        hash.Add(Elapsed);
        hash.Add(MoneySpent);
        hash.Add(MoneyEarned);
        hash.Add(FactionReputationGained);
        hash.Add(CompanyReputationGained);
        return hash.ToHashCode();
    }
}
