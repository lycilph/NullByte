using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

public sealed record StartStudyCommand(
    string CourseId,
    string? FacilityId = null,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<StudyStartResult>;

public sealed record StudyStartResult(string CourseId, string FacilityId, ActivityMode Mode);

public sealed record StartCrimeCommand(
    string CrimeId,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<CrimeStartResult>;

public sealed record CrimeStartResult(string CrimeId, ActivityMode Mode);

public sealed record StopActivityCommand : ICommand<bool>;

public sealed record SetActivityModeCommand(ActivityMode Mode) : ICommand<bool>;

public sealed record GetActivityCatalogQuery : IQuery<ActivityCatalogView>;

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

public sealed record CompanyView(
    string Id,
    string Name,
    string Description,
    double Reputation,
    bool IsEmployed,
    string CurrentRankId,
    ImmutableArray<CompanyRankView> Ranks);

public sealed record CompanyRankView(
    string Id,
    string Name,
    decimal SalaryPerSecond,
    double ReputationPerSecond,
    ImmutableDictionary<string, double> ExperiencePerSecond,
    ImmutableDictionary<string, int> RequiredSkills,
    double RequiredCompanyReputation,
    string RequirementsText,
    bool IsCurrent);

public sealed record CrimeView(
    string Id,
    string Name,
    string Description,
    TimeSpan Duration,
    double SuccessChance,
    decimal MoneyReward,
    ImmutableDictionary<string, double> SuccessExperience,
    ImmutableDictionary<string, double> FailureExperience);

public sealed record ActivityStarted(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    string CompanyId = "",
    string RankId = "",
    string CrimeId = "") : GameEvent;

public sealed record ActivityStopped(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityStopReason Reason,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    string CompanyId = "",
    string RankId = "",
    string CrimeId = "") : GameEvent;

public sealed record CrimeCompleted(
    string CrimeId,
    bool Succeeded,
    decimal MoneyAwarded,
    ImmutableDictionary<string, double> ExperienceGained) : GameEvent;
