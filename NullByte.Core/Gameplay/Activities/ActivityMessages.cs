using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

public sealed record StartStudyCommand(
    string CourseId,
    string? FacilityId = null,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<StudyStartResult>;

public sealed record StudyStartResult(string CourseId, string FacilityId, ActivityMode Mode);

public sealed record StartTrainingCommand(
    string CourseId,
    string? FacilityId = null,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<TrainingStartResult>;

public sealed record TrainingStartResult(string CourseId, string FacilityId, ActivityMode Mode);

public sealed record StartCrimeCommand(
    string CrimeId,
    ActivityMode Mode = ActivityMode.Focused,
    bool Repeat = true) : ICommand<CrimeStartResult>;

public sealed record CrimeStartResult(string CrimeId, ActivityMode Mode);

public sealed record StopActivityCommand : ICommand<bool>;

public sealed record SetActivityModeCommand(ActivityMode Mode) : ICommand<bool>;

public sealed record GetActivityCatalogQuery : IQuery<ActivityCatalogQueryResult>;

public sealed record ActivityStarted(ActivityTarget Target, ActivityMode Mode) : GameEvent;

public sealed record ActivityStopped(ActivityTarget Target, ActivityStopReason Reason) : GameEvent;

public sealed record CrimeCompleted(
    string CrimeId,
    bool Succeeded,
    decimal MoneyAwarded,
    ImmutableDictionary<string, double> ExperienceGained) : GameEvent;
