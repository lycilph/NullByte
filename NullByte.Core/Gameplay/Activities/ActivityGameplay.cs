using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

public sealed record StartStudyCommand(
    string CourseId,
    string? FacilityId = null,
    ActivityMode Mode = ActivityMode.Focused) : ICommand<StudyStartResult>;

public sealed record StudyStartResult(string CourseId, string FacilityId, ActivityMode Mode);

public sealed record StopActivityCommand : ICommand<bool>;

public sealed record SetActivityModeCommand(ActivityMode Mode) : ICommand<bool>;

public sealed record GetStudyCatalogQuery : IQuery<StudyCatalogView>;

public sealed record StudyCatalogView(
    ImmutableArray<StudyFacilityView> Facilities,
    ImmutableArray<StudyCourseView> Courses);

public sealed record StudyFacilityView(
    string Id,
    string Name,
    double ExperienceMultiplier,
    decimal CostMultiplier);

public sealed record StudyCourseView(
    string Id,
    string Name,
    decimal CostPerSecond,
    ImmutableArray<string> AllowedFacilityIds,
    ImmutableArray<StudyOfferView> Offers);

public sealed record StudyOfferView(
    string FacilityId,
    decimal CostPerSecond,
    double HackingExperiencePerSecond);

public sealed record ActivityStarted(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking) : GameEvent;

public sealed record ActivityStopped(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityStopReason Reason,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking) : GameEvent;
