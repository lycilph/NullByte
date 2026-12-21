using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Operations;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<StudyStartResult> Handle(StartStudyCommand command, Actor actor)
    {
        if (state.Activities.IsActive)
        {
            return CommandResult<StudyStartResult>.Rejected(
                "activity-already-running",
                $"Stop the current {state.Activities.Kind.ToString().ToLowerInvariant()} before starting another activity.");
        }

        if (!Enum.IsDefined(command.Mode))
            return CommandResult<StudyStartResult>.Rejected("activity-invalid", "That activity request is invalid.");

        var course = state.Content.FindStudyCourse(command.CourseId);
        if (course is null)
            return CommandResult<StudyStartResult>.Rejected("activity-definition-not-found", "Choose an available course and facility.");

        StudyFacilityDefinition? facility;
        if (string.IsNullOrWhiteSpace(command.FacilityId))
        {
            facility = FindCheapestStudyFacility(course);
        }
        else
        {
            facility = state.Content.FindStudyFacility(command.FacilityId);
            if (facility is null || !IsFacilityAllowed(course, facility))
                facility = null;
        }

        if (facility is null)
        {
            return CommandResult<StudyStartResult>.Rejected(
                "activity-definition-not-found",
                "Choose an available course and facility.");
        }

        var initialCost = ActivityFormulas.CalculateStudyCost(
            course.CostPerSecond,
            facility.CostMultiplier,
            TimeSpan.FromSeconds(1),
            state.Balance);
        if (initialCost > state.Player.Money)
            return CommandResult<StudyStartResult>.Rejected("insufficient-funds", "You cannot afford this course.");

        state.Activities.Start(ActivityKind.Study, course.Id, facility.Id, command.Mode);
        Emit(new ActivityStarted(ActivityKind.Study, course.Id, facility.Id, command.Mode));
        return CommandResult<StudyStartResult>.Success(new StudyStartResult(course.Id, facility.Id, command.Mode));
    }

    private CommandResult<bool> Handle(StopActivityCommand command, Actor actor)
    {
        if (!state.Activities.IsActive)
            return CommandResult<bool>.Rejected("no-active-activity", "No activity is active.");

        var stopped = new ActivityStopped(
            state.Activities.Kind,
            state.Activities.CourseId,
            state.Activities.FacilityId,
            ActivityStopReason.Stopped);
        state.Activities.Stop();
        Emit(stopped);
        return CommandResult<bool>.Success(true);
    }

    private CommandResult<bool> Handle(SetActivityModeCommand command, Actor actor)
    {
        if (!Enum.IsDefined(command.Mode))
            return CommandResult<bool>.Rejected("activity-mode-invalid", "Choose focused or background mode.");
        if (!state.Activities.IsActive)
            return CommandResult<bool>.Rejected("no-active-activity", "No activity is active.");

        state.Activities.SetMode(command.Mode);
        return CommandResult<bool>.Success(true);
    }

    private StudyCatalogView Handle(GetStudyCatalogQuery query)
    {
        var facilities = state.Content.StudyFacilities
            .Select(facility => new StudyFacilityView(
                facility.Id,
                facility.Name,
                facility.ExperienceMultiplier,
                facility.CostMultiplier))
            .ToImmutableArray();

        var courses = state.Content.StudyCourses
            .Select(course => new StudyCourseView(
                course.Id,
                course.Name,
                course.CostPerSecond,
                course.AllowedFacilityIds.IsDefault ? ImmutableArray<string>.Empty : course.AllowedFacilityIds,
                state.Content.StudyFacilities
                    .Where(facility => IsFacilityAllowed(course, facility))
                    .Select(facility => new StudyOfferView(
                        facility.Id,
                        ActivityFormulas.CalculateStudyCost(
                            course.CostPerSecond,
                            facility.CostMultiplier,
                            TimeSpan.FromSeconds(1),
                            state.Balance),
                        ActivityFormulas.CalculateStudyExperiencePerSecond(
                            course,
                            facility,
                            ActivityMode.Focused,
                            state.Balance)))
                    .ToImmutableArray()))
            .ToImmutableArray();

        return new StudyCatalogView(facilities, courses);
    }

    private void AdvanceActivity(TimeSpan fixedStep)
    {
        if (!state.Activities.IsActive || state.Activities.Kind != ActivityKind.Study)
            return;

        var course = state.Content.FindStudyCourse(state.Activities.CourseId);
        var facility = state.Content.FindStudyFacility(state.Activities.FacilityId);
        if (course is null || facility is null)
            throw new InvalidOperationException("The active course definition is unavailable.");

        var cost = ActivityFormulas.CalculateStudyCost(
            course.CostPerSecond,
            facility.CostMultiplier,
            fixedStep,
            state.Balance);
        if (cost > state.Player.Money)
        {
            var stopped = new ActivityStopped(
                state.Activities.Kind,
                state.Activities.CourseId,
                state.Activities.FacilityId,
                ActivityStopReason.InsufficientFunds);
            state.Activities.Stop();
            Emit(stopped);
            return;
        }

        var experiencePerSecond = ActivityFormulas.CalculateStudyExperiencePerSecond(
            course,
            facility,
            state.Activities.Mode,
            state.Balance);
        var experience = experiencePerSecond * fixedStep.TotalSeconds;
        var levelBefore = state.Player.GetHackingLevel(state.Balance);

        state.Player.Money -= cost;
        state.Player.HackingExperience += experience;
        state.Activities.Advance(fixedStep, cost, experience);

        var levelAfter = state.Player.GetHackingLevel(state.Balance);
        if (levelAfter > levelBefore)
            Emit(new SkillLevelGained("hacking", levelBefore, levelAfter));
    }

    private StudyFacilityDefinition? FindCheapestStudyFacility(StudyCourseDefinition course) =>
        state.Content.StudyFacilities
            .Where(facility => IsFacilityAllowed(course, facility))
            .OrderBy(facility => ActivityFormulas.CalculateStudyCost(
                course.CostPerSecond,
                facility.CostMultiplier,
                TimeSpan.FromSeconds(1),
                state.Balance))
            .FirstOrDefault();

    private static bool IsFacilityAllowed(StudyCourseDefinition course, StudyFacilityDefinition facility) =>
        course.AllowedFacilityIds.IsDefaultOrEmpty ||
        course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase);
}
