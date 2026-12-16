using NullByte.Core.Gameplay.Catalogs;
using NullByte.Domain.Activities;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay.Activities;

public sealed record StartActivityCommand(
    ActivityArea Kind,
    string DefinitionId,
    string? FacilityId = null,
    string? CareerId = null,
    ActivityAttentionMode Mode = ActivityAttentionMode.Focused,
    bool Repeat = true) : ICommand<string>;

public sealed record StopActivityCommand : ICommand<string>;

public sealed record SetActivityModeCommand(ActivityAttentionMode Mode) : ICommand<string>;

public sealed class StartActivityCommandHandler(ActivityCatalog catalog, SkillFormulas skills, ActivityFormulas activityFormulas)
    : ICommandHandler<StartActivityCommand, string>
{
    public CommandResult<string> Handle(
        StartActivityCommand command,
        NullByte.Domain.GameState state,
        CommandContext context)
    {
        if (state.Activities.Current is { } current)
        {
            return CommandResult<string>.Rejected(
                "activity-already-running",
                $"Stop {current.Kind} before starting another activity.");
        }

        if (!Enum.IsDefined(command.Mode) || !Enum.IsDefined(command.Kind))
        {
            return CommandResult<string>.Rejected("activity-invalid", "That activity request is invalid.");
        }

        var domainMode = command.Mode == ActivityAttentionMode.Focused
            ? ActivityMode.Focused
            : ActivityMode.Background;
        var domainKind = ToDomainKind(command.Kind);
        Activity activity;
        (string CompanyId, string CareerId, int RankIndex)? employmentUpdate = null;

        if (domainKind is ActivityKind.Study or ActivityKind.Training)
        {
            var course = catalog.Courses.FirstOrDefault(definition =>
                definition.Id.Equals(command.DefinitionId, StringComparison.OrdinalIgnoreCase) && definition.Kind == domainKind);
            var facility = catalog.Facilities.FirstOrDefault(definition =>
                definition.Id.Equals(command.FacilityId, StringComparison.OrdinalIgnoreCase) && definition.Kind == domainKind);

            if (course is null || facility is null ||
                (!course.AllowedFacilityIds.IsDefaultOrEmpty && !course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase)))
            {
                return CommandResult<string>.Rejected(
                    "activity-definition-not-found",
                    "Choose an available course and facility.");
            }

            var initialCost = activityFormulas.ClassCost(course.CostPerSecond, facility.CostMultiplier, TimeSpan.FromSeconds(1));
            if (initialCost > state.Player.Money)
            {
                return CommandResult<string>.Rejected("insufficient-funds", "You cannot afford this course.");
            }

            activity = new Activity(domainKind, course.Id, domainMode, facilityId: facility.Id);
        }
        else if (domainKind == ActivityKind.Work)
        {
            var company = catalog.Companies.FirstOrDefault(definition =>
                definition.Id.Equals(command.DefinitionId, StringComparison.OrdinalIgnoreCase));
            if (company is null || company.Careers.IsEmpty)
            {
                return CommandResult<string>.Rejected("activity-definition-not-found", "Choose an available company.");
            }

            var held = state.Employment.GetJob(company.Id);
            var careerId = command.CareerId ?? held?.Career ?? company.Careers[0].Id;
            var career = company.Careers.FirstOrDefault(definition =>
                definition.Id.Equals(careerId, StringComparison.OrdinalIgnoreCase));
            if (career is null || career.Ranks.IsEmpty)
            {
                return CommandResult<string>.Rejected("activity-career-not-found", "Choose an available career path.");
            }

            var reputation = state.Employment.GetReputation(company.Id);
            var highestQualifiedRank = FindHighestQualifiedRank(career, state, reputation);
            if (held is { } currentJob && currentJob.Career.Equals(career.Id, StringComparison.OrdinalIgnoreCase))
            {
                highestQualifiedRank = Math.Max(highestQualifiedRank, currentJob.Rank);
            }

            if (highestQualifiedRank < 0)
            {
                return CommandResult<string>.Rejected(
                    "activity-requirements-not-met",
                    "You do not meet the entry requirements for this career.");
            }

            activity = new Activity(
                ActivityKind.Work,
                company.Id,
                domainMode,
                companyId: company.Id,
                careerId: career.Id,
                rankIndex: highestQualifiedRank);
            employmentUpdate = (company.Id, career.Id, highestQualifiedRank);
        }
        else
        {
            var crime = catalog.Crimes.FirstOrDefault(definition =>
                definition.Id.Equals(command.DefinitionId, StringComparison.OrdinalIgnoreCase));
            if (crime is null)
            {
                return CommandResult<string>.Rejected("activity-definition-not-found", "Choose an available crime.");
            }

            activity = new Activity(ActivityKind.Crime, crime.Id, domainMode, crime.DurationSeconds, command.Repeat);
        }

        if (!state.Activities.TryStart(activity))
        {
            return CommandResult<string>.Rejected("activity-already-running", "Stop the current activity first.");
        }

        if (employmentUpdate is { } employment)
        {
            state.Employment.SetJob(employment.CompanyId, employment.CareerId, employment.RankIndex);
        }

        if (activity.Kind is ActivityKind.Study or ActivityKind.Training or ActivityKind.Work)
        {
            context.PublishFact(new ActivityStartedFact(
                activity.Kind,
                activity.DefinitionId,
                activity.FacilityId,
                activity.CompanyId,
                activity.CareerId));
        }

        return CommandResult<string>.Success($"Started {activity.Kind}: {activity.DefinitionId}.");
    }

    private int FindHighestQualifiedRank(Career career, NullByte.Domain.GameState state, double reputation)
    {
        var highest = -1;
        for (var index = 0; index < career.Ranks.Length; index++)
        {
            var rank = career.Ranks[index];
            if (rank.RequiredReputation > reputation || rank.RequiredLevels.Any(requirement =>
                    skills.CalculateLevel(requirement.Key, state.Player.Skills.GetExperience(requirement.Key)) < requirement.Value))
            {
                break;
            }

            highest = index;
        }

        return highest;
    }

    private static ActivityKind ToDomainKind(ActivityArea area) => area switch
    {
        ActivityArea.Study => ActivityKind.Study,
        ActivityArea.Training => ActivityKind.Training,
        ActivityArea.Work => ActivityKind.Work,
        ActivityArea.Crime => ActivityKind.Crime,
        _ => throw new ArgumentOutOfRangeException(nameof(area))
    };
}


public sealed record StartFactionWorkCommand(
    string FactionId,
    string WorkKind,
    ActivityAttentionMode Mode = ActivityAttentionMode.Focused) : ICommand<string>;

public sealed class StartFactionWorkCommandHandler(FactionCatalog catalog)
    : ICommandHandler<StartFactionWorkCommand, string>
{
    public CommandResult<string> Handle(StartFactionWorkCommand command, NullByte.Domain.GameState state, CommandContext context)
    {
        if (state.Activities.Current is { } current)
            return CommandResult<string>.Rejected("activity-already-running", $"Stop {current.Kind} before starting faction work.");
        if (!Enum.IsDefined(command.Mode) ||
            !Enum.TryParse<FactionWorkKind>(command.WorkKind, ignoreCase: true, out var workKind) ||
            !Enum.IsDefined(workKind) ||
            !catalog.TryGet(command.FactionId, out var faction) || faction is null)
            return CommandResult<string>.Rejected("faction-work-invalid", "Choose a valid faction and work type.");
        if (!state.Factions.IsJoined(faction.Id))
            return CommandResult<string>.Rejected("faction-membership-required", $"You are not a member of {faction.Name}.");
        if (!faction.WorkKinds.Contains(workKind))
            return CommandResult<string>.Rejected("faction-work-unavailable", $"{faction.Name} does not offer {workKind.ToString().ToLowerInvariant()} work.");

        var mode = command.Mode == ActivityAttentionMode.Focused ? ActivityMode.Focused : ActivityMode.Background;
        var activity = new Activity(
            ActivityKind.FactionWork, faction.Id, mode,
            factionWorkKind: workKind,
            factionFavorAtStart: state.Factions.GetFavor(faction.Id));
        return state.Activities.TryStart(activity)
            ? CommandResult<string>.Success($"Started {workKind.ToString().ToLowerInvariant()} work for {faction.Name}.")
            : CommandResult<string>.Rejected("activity-already-running", "Stop the current activity first.");
    }
}

public sealed class StopActivityCommandHandler : ICommandHandler<StopActivityCommand, string>
{
    public CommandResult<string> Handle(
        StopActivityCommand command,
        NullByte.Domain.GameState state,
        CommandContext context)
    {
        if (state.Activities.Stop() is null)
        {
            return CommandResult<string>.Rejected("no-active-activity", "No activity is active.");
        }

        return CommandResult<string>.Success("Activity stopped.");
    }
}

public sealed class SetActivityModeCommandHandler : ICommandHandler<SetActivityModeCommand, string>
{
    public CommandResult<string> Handle(
        SetActivityModeCommand command,
        NullByte.Domain.GameState state,
        CommandContext context)
    {
        if (!Enum.IsDefined(command.Mode))
        {
            return CommandResult<string>.Rejected("activity-mode-invalid", "Choose focused or background mode.");
        }

        var domainMode = command.Mode == ActivityAttentionMode.Focused
            ? ActivityMode.Focused
            : ActivityMode.Background;
        return state.Activities.SetMode(domainMode)
            ? CommandResult<string>.Success("Activity mode updated.")
            : CommandResult<string>.Rejected("no-active-activity", "No activity is active.");
    }
}
