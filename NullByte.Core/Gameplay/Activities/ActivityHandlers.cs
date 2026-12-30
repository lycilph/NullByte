using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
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
        IGameContext context) =>
        StartCourse(
            context,
            command.CourseId,
            command.FacilityId,
            command.Mode,
            FacilityKind.University,
            (course, facility) => new StudyStartResult(course.Id, facility.Id, command.Mode));

    public static CommandResult<TrainingStartResult> Handle(
        StartTrainingCommand command,
        Actor actor,
        IGameContext context) =>
        StartCourse(
            context,
            command.CourseId,
            command.FacilityId,
            command.Mode,
            FacilityKind.Gym,
            (course, facility) => new TrainingStartResult(course.Id, facility.Id, command.Mode));

    public static CommandResult<CrimeStartResult> Handle(
        StartCrimeCommand command,
        Actor actor,
        IGameContext context)
    {
        if (ActivityOperations.ValidateStart<CrimeStartResult>(context, command.Mode) is { } rejection)
            return rejection;

        var crime = context.Content.FindCrime(command.CrimeId);
        if (crime is null)
            return CommandResult<CrimeStartResult>.Rejected("activity-definition-not-found", "That crime is not available.");

        ActivityOperations.Start(
            context,
            new ActivityTarget.Crime(crime.Id),
            command.Mode,
            command.Repeat);
        return CommandResult<CrimeStartResult>.Success(new CrimeStartResult(crime.Id, command.Mode));
    }

    public static CommandResult<bool> Handle(StopActivityCommand command, Actor actor, IGameContext context)
    {
        if (!context.Activities.IsActive)
            return CommandResult<bool>.Rejected("no-active-activity", "No activity is active.");

        ActivityOperations.Stop(context, ActivityStopReason.Stopped);
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<bool> Handle(SetActivityModeCommand command, Actor actor, IGameContext context)
    {
        if (!Enum.IsDefined(command.Mode))
            return CommandResult<bool>.Rejected("activity-mode-invalid", "Choose focused or background mode.");
        if (!context.Activities.IsActive)
            return CommandResult<bool>.Rejected("no-active-activity", "No activity is active.");

        context.Activities.SetMode(command.Mode);
        return CommandResult<bool>.Success(true);
    }

    public static ActivityCatalogQueryResult Handle(GetActivityCatalogQuery query, IGameContext context)
    {
        var modifiers = context.GetAugmentationModifiers();
        var facilities = context.Content.Facilities
            .Select(facility => new FacilityQueryResult(
                facility.Id,
                facility.Name,
                facility.Kind,
                facility.ExperienceMultiplier,
                facility.CostMultiplier))
            .ToImmutableArray();

        var courses = context.Content.Courses
            .Select(course => new CourseQueryResult(
                course.Id,
                course.Name,
                course.Kind,
                course.CostPerSecond,
                course.AllowedFacilityIds.IsDefault ? ImmutableArray<string>.Empty : course.AllowedFacilityIds,
                context.Content.Facilities
                    .Where(facility => IsFacilityAllowed(course, facility))
                    .Select(facility => new CourseOfferQueryResult(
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
                var currentCareerId = isEmployed ? context.Companies.GetEmployedCareerId(company.Id) ?? string.Empty : string.Empty;
                var currentRankId = isEmployed ? context.Companies.GetEmployedRankId(company.Id) ?? string.Empty : string.Empty;
                var careers = company.Careers
                    .Select(career => new CompanyCareerQueryResult(
                        career.Id,
                        career.Name,
                        career.Ranks
                            .Select(rank => new CompanyRankQueryResult(
                                rank.Id,
                                rank.Name,
                                career.Id,
                                rank.SalaryPerSecond,
                                rank.ReputationPerSecond,
                                ActivityFormulas.CalculateJobExperiencePerSecond(
                                    rank,
                                    context.Balance,
                                    modifiers),
                                rank.RequiredSkills,
                                rank.RequiredCompanyReputation,
                                RequirementRules.FormatRank(context.Content, company, rank),
                                isEmployed &&
                                string.Equals(career.Id, currentCareerId, StringComparison.OrdinalIgnoreCase) &&
                                string.Equals(rank.Id, currentRankId, StringComparison.OrdinalIgnoreCase),
                                ActivityFormulas.CalculateJobSalaryPerSecond(
                                    rank,
                                    context.Balance,
                                    modifiers),
                                ActivityFormulas.CalculateJobReputationPerSecond(
                                    rank,
                                    company,
                                    context.Balance,
                                    modifiers,
                                    context.GetSkillLevel),
                                rank.ReputationWeights))
                            .ToImmutableArray()))
                    .ToImmutableArray();
                return new CompanyQueryResult(
                    company.Id,
                    company.Name,
                    company.Description,
                    context.Companies.GetReputation(company.Id),
                    isEmployed,
                    currentCareerId,
                    currentRankId,
                    careers);
            })
            .ToImmutableArray();

        var crimes = context.Content.Crimes
            .Select(crime =>
            {
                var modifiers = context.GetAugmentationModifiers();
                return new CrimeQueryResult(
                    crime.Id,
                    crime.Name,
                    crime.Description,
                    crime.Duration,
                    ActivityFormulas.CalculateCrimeChance(crime, context.Balance, modifiers, context.GetSkillLevel),
                    (decimal)ActivityFormulas.CalculateCrimeMoney(crime, ActivityMode.Focused, context.Balance, modifiers),
                    ActivityFormulas.CalculateCrimeExperience(
                        crime,
                        succeeded: true,
                        ActivityMode.Focused,
                        context.Balance,
                        modifiers),
                    ActivityFormulas.CalculateCrimeExperience(
                        crime,
                        succeeded: false,
                        ActivityMode.Focused,
                        context.Balance,
                        modifiers),
                    crime.SuccessWeights);
            })
            .ToImmutableArray();

        return new ActivityCatalogQueryResult(facilities, courses, companies, crimes);
    }

    public static void Advance(IGameContext context)
    {
        switch (context.Activities.Target)
        {
            case ActivityTarget.Study study:
                AdvanceCourse(context, study.CourseId, study.FacilityId, FacilityKind.University);
                break;
            case ActivityTarget.Training training:
                AdvanceCourse(context, training.CourseId, training.FacilityId, FacilityKind.Gym);
                break;
            case ActivityTarget.FactionWork faction:
                AdvanceFactionWork(context, faction);
                break;
            case ActivityTarget.CompanyWork company:
                AdvanceCompanyWork(context, company);
                break;
            case ActivityTarget.Crime crime:
                AdvanceCrime(context, crime);
                break;
            case null:
                return;
            default:
                throw new InvalidOperationException("Unsupported activity target.");
        }
    }

    private static CommandResult<TResult> StartCourse<TResult>(
        IGameContext context,
        string courseId,
        string? facilityId,
        ActivityMode mode,
        FacilityKind kind,
        Func<CourseDefinition, FacilityDefinition, TResult> resultFactory)
    {
        if (ActivityOperations.ValidateStart<TResult>(context, mode) is { } rejection)
            return rejection;

        var course = context.Content.FindCourse(courseId);
        if (course is null || course.Kind != kind)
        {
            return CommandResult<TResult>.Rejected(
                "activity-definition-not-found",
                "Choose an available course and facility.");
        }

        FacilityDefinition? facility;
        if (string.IsNullOrWhiteSpace(facilityId))
        {
            facility = FindCheapestFacility(context, course);
        }
        else
        {
            facility = context.Content.FindFacility(facilityId);
            if (facility is null || facility.Kind != kind || !IsFacilityAllowed(course, facility))
                facility = null;
        }

        if (facility is null)
        {
            return CommandResult<TResult>.Rejected(
                "activity-definition-not-found",
                "Choose an available course and facility.");
        }

        var initialCost = ActivityFormulas.CalculateCourseCost(
            course,
            facility,
            TimeSpan.FromSeconds(1),
            context.Balance);
        if (initialCost > context.Player.Money)
            return CommandResult<TResult>.Rejected("insufficient-funds", "You cannot afford this course.");

        ActivityTarget target = kind == FacilityKind.Gym
            ? new ActivityTarget.Training(course.Id, facility.Id)
            : new ActivityTarget.Study(course.Id, facility.Id);
        ActivityOperations.Start(context, target, mode);
        return CommandResult<TResult>.Success(resultFactory(course, facility));
    }

    private static void AdvanceCourse(
        IGameContext context,
        string courseId,
        string facilityId,
        FacilityKind kind)
    {
        var activity = context.Activities;
        var course = context.Content.FindCourse(courseId);
        var facility = context.Content.FindFacility(facilityId);
        if (course is null || facility is null || course.Kind != kind || facility.Kind != kind || !IsFacilityAllowed(course, facility))
            throw new InvalidOperationException("The active course definition is unavailable.");

        var cost = ActivityFormulas.CalculateCourseCost(course, facility, context.FixedStep, context.Balance);
        if (cost > context.Player.Money)
        {
            ActivityOperations.Stop(context, ActivityStopReason.InsufficientFunds);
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
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value * seconds, StringComparer.Ordinal);

        context.Player.Money -= cost;
        activity.AdvanceElapsed(context.FixedStep);
        activity.AddMoneySpent(cost);
        foreach (var (skillId, amount) in gains)
            activity.AddExperience(skillId, amount);
        SkillAwards.AwardExperience(context, gains);
    }

    private static void AdvanceFactionWork(IGameContext context, ActivityTarget.FactionWork work)
    {
        var activity = context.Activities;
        var faction = context.Content.FindFaction(work.FactionId);
        if (faction is null)
            throw new InvalidOperationException("The active faction definition is unavailable.");
        if (!context.Factions.IsJoined(faction.Id))
            throw new InvalidOperationException("The active faction work requires faction membership.");
        if (!Enum.IsDefined(work.WorkKind) ||
            (!faction.WorkKinds.IsDefaultOrEmpty && !faction.WorkKinds.Contains(work.WorkKind)))
            throw new InvalidOperationException("The active faction does not offer this work kind.");

        var modifiers = context.GetAugmentationModifiers();
        var rates = FactionFormulas.CalculateWorkRates(
            work.WorkKind,
            context.Factions.GetFavor(faction.Id),
            activity.Mode,
            context.Balance,
            modifiers,
            context.GetSkillLevel);
        var seconds = context.FixedStep.TotalSeconds;
        var reputation = rates.ReputationPerSecond * seconds;
        var gains = rates.ExperiencePerSecond
            .ToDictionary(pair => pair.Key, pair => pair.Value * seconds, StringComparer.Ordinal)
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        context.Factions.AddReputation(faction.Id, reputation);
        activity.AdvanceElapsed(context.FixedStep);
        activity.AddFactionReputation(reputation);
        foreach (var (skillId, amount) in gains)
            activity.AddExperience(skillId, amount);
        SkillAwards.AwardExperience(context, gains);
        EmitNewFactionInvitations(context);
    }

    private static void AdvanceCompanyWork(IGameContext context, ActivityTarget.CompanyWork work)
    {
        var activity = context.Activities;
        var company = context.Content.FindCompany(work.CompanyId);
        if (company is null)
            throw new InvalidOperationException("The active company definition is unavailable.");
        if (!context.Companies.IsEmployedAt(company.Id))
            throw new InvalidOperationException("The active company work requires employment.");
        var career = company.FindCareer(work.CareerId);
        if (career is null)
            throw new InvalidOperationException("The active company career is unavailable.");
        var rank = career.FindRank(context.Companies.GetEmployedRankId(company.Id));
        if (rank is null || !string.Equals(rank.Id, work.RankId, StringComparison.OrdinalIgnoreCase))
        {
            var targetRank = career.FindRank(work.RankId);
            if (targetRank is null)
                throw new InvalidOperationException("The active company rank is unavailable.");
            rank = targetRank;
        }

        var modifiers = context.GetAugmentationModifiers();
        var rewardFactor = ActivityFormulas.RewardFactor(activity.Mode, context.Balance);
        var seconds = context.FixedStep.TotalSeconds;
        var salaryPerSecond = ActivityFormulas.CalculateJobSalaryPerSecond(rank, context.Balance, modifiers) * rewardFactor;
        var salary = decimal.Round((decimal)(salaryPerSecond * seconds), 6, MidpointRounding.ToZero);
        var reputation = ActivityFormulas.CalculateJobReputationPerSecond(
            rank,
            company,
            context.Balance,
            modifiers,
            context.GetSkillLevel) * rewardFactor * seconds;
        var gains = ActivityFormulas.CalculateJobExperiencePerSecond(rank, context.Balance, modifiers)
            .ToImmutableDictionary(
                pair => pair.Key,
                pair => pair.Value * rewardFactor * seconds,
                StringComparer.Ordinal);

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
            var rankIndex = career.FindRankIndex(context.Companies.GetEmployedRankId(company.Id));
            if (rankIndex < 0 || rankIndex >= career.Ranks.Length - 1)
                break;
            var next = career.Ranks[rankIndex + 1];
            if (!RequirementRules.MeetsRank(RequirementRules.From(context), next, company.Id))
                break;
            var previousId = career.Ranks[rankIndex].Id;
            context.Companies.Promote(company.Id, next.Id);
            activity.SetRank(next.Id);
            context.Emit(new CompanyPromoted(company.Id, career.Id, previousId, next.Id));
        }

        EmitNewFactionInvitations(context);
    }

    private static void AdvanceCrime(IGameContext context, ActivityTarget.Crime work)
    {
        var activity = context.Activities;
        var crime = context.Content.FindCrime(work.CrimeId);
        if (crime is null)
            throw new InvalidOperationException("The active crime definition is unavailable.");

        var previousElapsed = activity.Elapsed;
        var newElapsed = previousElapsed + context.FixedStep;
        var previousCompletions = previousElapsed.Ticks / crime.Duration.Ticks;
        var newCompletions = newElapsed.Ticks / crime.Duration.Ticks;
        if (newCompletions <= previousCompletions)
        {
            activity.AdvanceElapsed(context.FixedStep);
            return;
        }

        var repeat = activity.Repeat;
        var completionsToResolve = repeat
            ? newCompletions - previousCompletions
            : 1L;
        if (repeat)
        {
            activity.AdvanceElapsed(context.FixedStep);
        }
        else
        {
            var completionElapsed = TimeSpan.FromTicks((previousCompletions + 1) * crime.Duration.Ticks);
            activity.AdvanceElapsed(completionElapsed - previousElapsed);
        }

        var modifiers = context.GetAugmentationModifiers();
        for (var offset = 0L; offset < completionsToResolve; offset++)
        {
            var chance = ActivityFormulas.CalculateCrimeChance(
                crime,
                context.Balance,
                modifiers,
                context.GetSkillLevel);
            var success = context.Random.NextDouble() < chance;
            var money = success
                ? (decimal)ActivityFormulas.CalculateCrimeMoney(crime, activity.Mode, context.Balance, modifiers)
                : 0m;
            var gains = ActivityFormulas.CalculateCrimeExperience(
                crime,
                success,
                activity.Mode,
                context.Balance,
                modifiers);
            if (money > 0m)
            {
                context.Player.Money += money;
                activity.AddMoneyEarned(money);
            }
            foreach (var (skillId, amount) in gains)
                activity.AddExperience(skillId, amount);
            activity.RecordCrimeAttempt(success);
            context.Emit(new CrimeCompleted(crime.Id, success, money, gains));
            SkillAwards.AwardExperience(context, gains);
            if (!repeat)
            {
                ActivityOperations.Stop(context, ActivityStopReason.Completed);
                break;
            }
        }

        EmitNewFactionInvitations(context);
    }

    private static void EmitNewFactionInvitations(IGameContext context)
    {
        foreach (var factionId in context.Factions.InviteEligible(RequirementRules.From(context)))
            context.Emit(new FactionInvited(factionId));
    }

    private static FacilityDefinition? FindCheapestFacility(IGameContext context, CourseDefinition course) =>
        context.Content.Facilities
            .Where(facility => IsFacilityAllowed(course, facility))
            .OrderBy(facility => ActivityFormulas.CalculateCourseCost(
                course,
                facility,
                TimeSpan.FromSeconds(1),
                context.Balance))
            .FirstOrDefault();

    internal static bool IsFacilityAllowed(CourseDefinition course, FacilityDefinition facility) =>
        facility.Kind == course.Kind &&
        (course.AllowedFacilityIds.IsDefaultOrEmpty ||
         course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase));
}
