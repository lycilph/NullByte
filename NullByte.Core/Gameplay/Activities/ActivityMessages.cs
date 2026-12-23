using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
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
