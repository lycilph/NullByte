using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

internal static class ActivityHandlers
{
    public static CommandResult<StudyStartResult> Handle(
        StartStudyCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (context.Activities.IsActive)
        {
            return CommandResult<StudyStartResult>.Rejected(
                "activity-already-running",
                $"Stop the current {context.Activities.Kind.ToString().ToLowerInvariant()} before starting another activity.");
        }

        if (!Enum.IsDefined(command.Mode))
            return CommandResult<StudyStartResult>.Rejected("activity-invalid", "That activity request is invalid.");

        var course = context.Content.FindCourse(command.CourseId);
        if (course is null)
            return CommandResult<StudyStartResult>.Rejected("activity-definition-not-found", "Choose an available course and facility.");

        FacilityDefinition? facility;
        if (string.IsNullOrWhiteSpace(command.FacilityId))
        {
            facility = FindCheapestFacility(context, course);
        }
        else
        {
            facility = context.Content.FindFacility(command.FacilityId);
            if (facility is null || !IsFacilityAllowed(course, facility))
                facility = null;
        }

        if (facility is null)
        {
            return CommandResult<StudyStartResult>.Rejected(
                "activity-definition-not-found",
                "Choose an available course and facility.");
        }

        var initialCost = ActivityFormulas.CalculateCourseCost(
            course,
            facility,
            TimeSpan.FromSeconds(1),
            context.Balance);
        if (initialCost > context.Player.Money)
            return CommandResult<StudyStartResult>.Rejected("insufficient-funds", "You cannot afford this course.");

        context.Activities.StartCourse(course.Id, facility.Id, command.Mode);
        context.Emit(new ActivityStarted(ActivityKind.Study, course.Id, facility.Id, command.Mode));
        return CommandResult<StudyStartResult>.Success(new StudyStartResult(course.Id, facility.Id, command.Mode));
    }

    public static CommandResult<CrimeStartResult> Handle(
        StartCrimeCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (context.Activities.IsActive)
        {
            return CommandResult<CrimeStartResult>.Rejected(
                "activity-already-running",
                $"Stop the current {context.Activities.Kind.ToString().ToLowerInvariant()} before starting another activity.");
        }

        if (!Enum.IsDefined(command.Mode))
            return CommandResult<CrimeStartResult>.Rejected("activity-invalid", "That activity request is invalid.");

        var crime = context.Content.FindCrime(command.CrimeId);
        if (crime is null)
            return CommandResult<CrimeStartResult>.Rejected("activity-definition-not-found", "That crime is not available.");

        context.Activities.StartCrime(crime.Id, command.Mode);
        context.Emit(new ActivityStarted(ActivityKind.Crime, string.Empty, string.Empty, command.Mode, CrimeId: crime.Id));
        return CommandResult<CrimeStartResult>.Success(new CrimeStartResult(crime.Id, command.Mode));
    }

    public static CommandResult<bool> Handle(StopActivityCommand command, Actor actor, IGameCommandContext context)
    {
        if (!context.Activities.IsActive)
            return CommandResult<bool>.Rejected("no-active-activity", "No activity is active.");

        var stopped = new ActivityStopped(
            context.Activities.Kind,
            context.Activities.CourseId,
            context.Activities.FacilityId,
            ActivityStopReason.Stopped,
            context.Activities.FactionId,
            context.Activities.WorkKind,
            context.Activities.CompanyId,
            context.Activities.RankId,
            context.Activities.CrimeId);
        context.Activities.Stop();
        context.Emit(stopped);
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<bool> Handle(SetActivityModeCommand command, Actor actor, IGameCommandContext context)
    {
        if (!Enum.IsDefined(command.Mode))
            return CommandResult<bool>.Rejected("activity-mode-invalid", "Choose focused or background mode.");
        if (!context.Activities.IsActive)
            return CommandResult<bool>.Rejected("no-active-activity", "No activity is active.");

        context.Activities.SetMode(command.Mode);
        return CommandResult<bool>.Success(true);
    }

    public static ActivityCatalogView Handle(GetActivityCatalogQuery query, IGameQueryContext context)
    {
        var modifiers = context.GetAugmentationModifiers();
        var facilities = context.Content.Facilities
            .Select(facility => new FacilityView(
                facility.Id,
                facility.Name,
                facility.ExperienceMultiplier,
                facility.CostMultiplier))
            .ToImmutableArray();

        var courses = context.Content.Courses
            .Select(course => new CourseView(
                course.Id,
                course.Name,
                course.CostPerSecond,
                course.AllowedFacilityIds.IsDefault ? ImmutableArray<string>.Empty : course.AllowedFacilityIds,
                context.Content.Facilities
                    .Where(facility => IsFacilityAllowed(course, facility))
                    .Select(facility => new CourseOfferView(
                        facility.Id,
                        ActivityFormulas.CalculateCourseCost(
                            course,
                            facility,
                            TimeSpan.FromSeconds(1),
                            context.Balance),
                        ActivityFormulas.CalculateCourseExperiencePerSecond(
                            course,
                            facility,
                            ActivityMode.Focused,
                            context.Balance,
                            modifiers)))
                    .ToImmutableArray()))
            .ToImmutableArray();

        var companies = context.Content.Companies
            .Select(company =>
            {
                var isEmployed = context.Companies.IsEmployedAt(company.Id);
                var currentRankId = isEmployed ? context.Companies.EmployedRankId ?? string.Empty : string.Empty;
                return new CompanyView(
                    company.Id,
                    company.Name,
                    company.Description,
                    context.Companies.GetReputation(company.Id),
                    isEmployed,
                    currentRankId,
                    company.Ranks
                        .Select(rank => new CompanyRankView(
                            rank.Id,
                            rank.Name,
                            rank.SalaryPerSecond,
                            rank.ReputationPerSecond,
                            ActivityFormulas.CalculateRewardExperience(rank.ExperiencePerSecond, 1d, modifiers),
                            rank.Requirements.Skills,
                            rank.Requirements.CompanyReputation,
                            RequirementRules.Format(context.Content, rank.Requirements),
                            isEmployed && string.Equals(rank.Id, currentRankId, StringComparison.OrdinalIgnoreCase)))
                        .ToImmutableArray());
            })
            .ToImmutableArray();

        var crimes = context.Content.Crimes
            .Select(crime => new CrimeView(
                crime.Id,
                crime.Name,
                crime.Description,
                crime.Duration,
                crime.SuccessChance,
                crime.MoneyReward,
                crime.SuccessExperience,
                crime.FailureExperience))
            .ToImmutableArray();

        return new ActivityCatalogView(facilities, courses, companies, crimes);
    }

    public static void Advance(IGameUpdateContext context)
    {
        if (!context.Activities.IsActive)
            return;

        switch (context.Activities.Kind)
        {
            case ActivityKind.Study:
                AdvanceStudy(context);
                break;
            case ActivityKind.FactionWork:
                AdvanceFactionWork(context);
                break;
            case ActivityKind.CompanyWork:
                AdvanceCompanyWork(context);
                break;
            case ActivityKind.Crime:
                AdvanceCrime(context);
                break;
            default:
                throw new InvalidOperationException($"Unsupported activity kind '{context.Activities.Kind}'.");
        }
    }

    private static void AdvanceStudy(IGameUpdateContext context)
    {
        var activity = context.Activities;
        var course = context.Content.FindCourse(activity.CourseId);
        var facility = context.Content.FindFacility(activity.FacilityId);
        if (course is null || facility is null)
            throw new InvalidOperationException("The active course definition is unavailable.");

        var cost = ActivityFormulas.CalculateCourseCost(course, facility, context.FixedStep, context.Balance);
        if (cost > context.Player.Money)
        {
            StopActivity(context, ActivityStopReason.InsufficientFunds);
            return;
        }

        var modifiers = context.GetAugmentationModifiers();
        var seconds = context.FixedStep.TotalSeconds;
        var gains = ActivityFormulas.CalculateCourseExperiencePerSecond(
            course,
            facility,
            activity.Mode,
            context.Balance,
            modifiers)
            .ToDictionary(pair => pair.Key, pair => pair.Value * seconds, StringComparer.Ordinal)
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        context.Player.Money -= cost;
        activity.AdvanceElapsed(context.FixedStep);
        activity.AddMoneySpent(cost);
        foreach (var (skillId, amount) in gains)
            activity.AddExperience(skillId, amount);
        SkillAwards.AwardExperience(context, gains);
    }

    private static void AdvanceFactionWork(IGameUpdateContext context)
    {
        var activity = context.Activities;
        var faction = context.Content.FindFaction(activity.FactionId);
        if (faction is null)
            throw new InvalidOperationException("The active faction definition is unavailable.");
        if (!context.Factions.IsJoined(faction.Id))
            throw new InvalidOperationException("The active faction work requires faction membership.");
        if (activity.WorkKind != FactionWorkKind.Hacking)
            throw new InvalidOperationException("Only hacking faction work is supported.");

        var modifiers = context.GetAugmentationModifiers();
        var rates = FactionFormulas.CalculateWorkRates(
            context.GetHackingLevel(),
            context.Factions.GetFavor(faction.Id),
            activity.Mode,
            context.Balance,
            modifiers);
        var seconds = context.FixedStep.TotalSeconds;
        var experience = rates.HackingExperiencePerSecond * seconds;
        var reputation = rates.ReputationPerSecond * seconds;
        var gains = ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, experience);

        context.Factions.AddReputation(faction.Id, reputation);
        activity.AdvanceElapsed(context.FixedStep);
        activity.AddFactionReputation(reputation);
        activity.AddExperience(SkillIds.Hacking, experience);
        SkillAwards.AwardExperience(context, gains);
    }

    private static void AdvanceCompanyWork(IGameUpdateContext context)
    {
        var activity = context.Activities;
        var company = context.Content.FindCompany(activity.CompanyId);
        if (company is null)
            throw new InvalidOperationException("The active company definition is unavailable.");
        if (!context.Companies.IsEmployedAt(company.Id))
            throw new InvalidOperationException("The active company work requires employment.");
        var rank = company.FindRank(context.Companies.EmployedRankId);
        if (rank is null)
            throw new InvalidOperationException("The active company rank is unavailable.");

        if (!string.Equals(activity.RankId, rank.Id, StringComparison.OrdinalIgnoreCase))
            activity.SetRank(rank.Id);

        var modifiers = context.GetAugmentationModifiers();
        var rewardFactor = ActivityFormulas.RewardFactor(activity.Mode, context.Balance);
        var seconds = context.FixedStep.Ticks / (decimal)TimeSpan.TicksPerSecond;
        var salary = decimal.Round(
            rank.SalaryPerSecond * seconds * (decimal)rewardFactor,
            6,
            MidpointRounding.ToZero);
        var reputation = rank.ReputationPerSecond * context.FixedStep.TotalSeconds * rewardFactor;
        var gains = ActivityFormulas.CalculateRewardExperience(rank.ExperiencePerSecond, rewardFactor, modifiers)
            .ToDictionary(pair => pair.Key, pair => pair.Value * context.FixedStep.TotalSeconds, StringComparer.Ordinal)
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        context.Player.Money += salary;
        context.Companies.AddReputation(company.Id, reputation);
        activity.AdvanceElapsed(context.FixedStep);
        activity.AddMoneyEarned(salary);
        activity.AddCompanyReputation(reputation);
        foreach (var (skillId, amount) in gains)
            activity.AddExperience(skillId, amount);
        SkillAwards.AwardExperience(context, gains);

        while (true)
        {
            var rankIndex = company.FindRankIndex(context.Companies.EmployedRankId);
            if (rankIndex < 0 || rankIndex >= company.Ranks.Length - 1)
                break;
            var next = company.Ranks[rankIndex + 1];
            if (!RequirementRules.Meets(RequirementRules.From(context), next.Requirements, company.Id))
                break;
            var previous = company.Ranks[rankIndex];
            context.Companies.Promote(next.Id);
            activity.SetRank(next.Id);
            context.Emit(new CompanyPromoted(company.Id, previous.Id, next.Id));
        }
    }

    private static void AdvanceCrime(IGameUpdateContext context)
    {
        var activity = context.Activities;
        var crime = context.Content.FindCrime(activity.CrimeId);
        if (crime is null)
            throw new InvalidOperationException("The active crime definition is unavailable.");

        var previousElapsed = activity.Elapsed;
        activity.AdvanceElapsed(context.FixedStep);
        var newElapsed = previousElapsed + context.FixedStep;
        var previousCompletions = previousElapsed.Ticks / crime.Duration.Ticks;
        var newCompletions = newElapsed.Ticks / crime.Duration.Ticks;
        if (newCompletions <= previousCompletions)
            return;

        var modifiers = context.GetAugmentationModifiers();
        var rewardFactor = ActivityFormulas.RewardFactor(activity.Mode, context.Balance);
        for (var completion = previousCompletions; completion < newCompletions; completion++)
        {
            var success = context.Random.NextDouble() < crime.SuccessChance;
            var money = success
                ? decimal.Round(crime.MoneyReward * (decimal)rewardFactor, 2, MidpointRounding.ToZero)
                : 0m;
            var gains = ActivityFormulas.CalculateRewardExperience(
                success ? crime.SuccessExperience : crime.FailureExperience,
                rewardFactor,
                modifiers);
            if (money > 0m)
            {
                context.Player.Money += money;
                activity.AddMoneyEarned(money);
            }
            foreach (var (skillId, amount) in gains)
                activity.AddExperience(skillId, amount);
            context.Emit(new CrimeCompleted(crime.Id, success, money, gains));
            SkillAwards.AwardExperience(context, gains);
        }
    }

    private static void StopActivity(IGameMutableContext context, ActivityStopReason reason)
    {
        var stopped = new ActivityStopped(
            context.Activities.Kind,
            context.Activities.CourseId,
            context.Activities.FacilityId,
            reason,
            context.Activities.FactionId,
            context.Activities.WorkKind,
            context.Activities.CompanyId,
            context.Activities.RankId,
            context.Activities.CrimeId);
        context.Activities.Stop();
        context.Emit(stopped);
    }

    private static FacilityDefinition? FindCheapestFacility(IGameCommandContext context, CourseDefinition course) =>
        context.Content.Facilities
            .Where(facility => IsFacilityAllowed(course, facility))
            .OrderBy(facility => ActivityFormulas.CalculateCourseCost(
                course,
                facility,
                TimeSpan.FromSeconds(1),
                context.Balance))
            .FirstOrDefault();

    private static bool IsFacilityAllowed(CourseDefinition course, FacilityDefinition facility) =>
        course.AllowedFacilityIds.IsDefaultOrEmpty ||
        course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase);
}
