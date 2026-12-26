using NullByte.Core.Gameplay.Companies;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

public sealed record ActivityCatalogQueryResult(
    ImmutableArray<FacilityQueryResult> Facilities,
    ImmutableArray<CourseQueryResult> Courses,
    ImmutableArray<CompanyQueryResult> Companies,
    ImmutableArray<CrimeQueryResult> Crimes);

public sealed record FacilityQueryResult(
    string Id,
    string Name,
    double ExperienceMultiplier,
    decimal CostMultiplier);

public sealed record CourseQueryResult(
    string Id,
    string Name,
    decimal CostPerSecond,
    ImmutableArray<string> AllowedFacilityIds,
    ImmutableArray<CourseOfferQueryResult> Offers);

public sealed record CourseOfferQueryResult(
    string FacilityId,
    decimal CostPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond);

public sealed record CrimeQueryResult(
    string Id,
    string Name,
    string Description,
    TimeSpan Duration,
    double SuccessChance,
    decimal MoneyReward,
    ImmutableDictionary<string, double> SuccessExperience,
    ImmutableDictionary<string, double> FailureExperience);
