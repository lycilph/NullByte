using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Gameplay.Skills;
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

        var course = state.Content.FindCourse(command.CourseId);
        if (course is null)
            return CommandResult<StudyStartResult>.Rejected("activity-definition-not-found", "Choose an available course and facility.");

        FacilityDefinition? facility;
        if (string.IsNullOrWhiteSpace(command.FacilityId))
        {
            facility = FindCheapestFacility(course);
        }
        else
        {
            facility = state.Content.FindFacility(command.FacilityId);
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
            state.Balance);
        if (initialCost > state.Player.Money)
            return CommandResult<StudyStartResult>.Rejected("insufficient-funds", "You cannot afford this course.");

        state.Activities.StartCourse(course.Id, facility.Id, command.Mode);
        Emit(new ActivityStarted(ActivityKind.Study, course.Id, facility.Id, command.Mode));
        return CommandResult<StudyStartResult>.Success(new StudyStartResult(course.Id, facility.Id, command.Mode));
    }

    private CommandResult<CrimeStartResult> Handle(StartCrimeCommand command, Actor actor)
    {
        if (state.Activities.IsActive)
        {
            return CommandResult<CrimeStartResult>.Rejected(
                "activity-already-running",
                $"Stop the current {state.Activities.Kind.ToString().ToLowerInvariant()} before starting another activity.");
        }

        if (!Enum.IsDefined(command.Mode))
            return CommandResult<CrimeStartResult>.Rejected("activity-invalid", "That activity request is invalid.");

        var crime = state.Content.FindCrime(command.CrimeId);
        if (crime is null)
            return CommandResult<CrimeStartResult>.Rejected("activity-definition-not-found", "That crime is not available.");

        state.Activities.StartCrime(crime.Id, command.Mode);
        Emit(new ActivityStarted(ActivityKind.Crime, string.Empty, string.Empty, command.Mode, CrimeId: crime.Id));
        return CommandResult<CrimeStartResult>.Success(new CrimeStartResult(crime.Id, command.Mode));
    }

    private CommandResult<bool> Handle(StopActivityCommand command, Actor actor)
    {
        if (!state.Activities.IsActive)
            return CommandResult<bool>.Rejected("no-active-activity", "No activity is active.");

        var stopped = new ActivityStopped(
            state.Activities.Kind,
            state.Activities.CourseId,
            state.Activities.FacilityId,
            ActivityStopReason.Stopped,
            state.Activities.FactionId,
            state.Activities.WorkKind,
            state.Activities.CompanyId,
            state.Activities.RankId,
            state.Activities.CrimeId);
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

    private ActivityCatalogView Handle(GetActivityCatalogQuery query)
    {
        var modifiers = state.GetAugmentationModifiers();
        var facilities = state.Content.Facilities
            .Select(facility => new FacilityView(
                facility.Id,
                facility.Name,
                facility.ExperienceMultiplier,
                facility.CostMultiplier))
            .ToImmutableArray();

        var courses = state.Content.Courses
            .Select(course => new CourseView(
                course.Id,
                course.Name,
                course.CostPerSecond,
                course.AllowedFacilityIds.IsDefault ? ImmutableArray<string>.Empty : course.AllowedFacilityIds,
                state.Content.Facilities
                    .Where(facility => IsFacilityAllowed(course, facility))
                    .Select(facility => new CourseOfferView(
                        facility.Id,
                        ActivityFormulas.CalculateCourseCost(
                            course,
                            facility,
                            TimeSpan.FromSeconds(1),
                            state.Balance),
                        ActivityFormulas.CalculateCourseExperiencePerSecond(
                            course,
                            facility,
                            ActivityMode.Focused,
                            state.Balance,
                            modifiers)))
                    .ToImmutableArray()))
            .ToImmutableArray();

        var companies = state.Content.Companies
            .Select(company =>
            {
                var isEmployed = state.Companies.IsEmployedAt(company.Id);
                var currentRankId = isEmployed ? state.Companies.EmployedRankId ?? string.Empty : string.Empty;
                return new CompanyView(
                    company.Id,
                    company.Name,
                    company.Description,
                    state.Companies.GetReputation(company.Id),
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
                            RequirementRules.Format(state.Content, rank.Requirements),
                            isEmployed && string.Equals(rank.Id, currentRankId, StringComparison.OrdinalIgnoreCase)))
                        .ToImmutableArray());
            })
            .ToImmutableArray();

        var crimes = state.Content.Crimes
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

    private void AdvanceActivity(TimeSpan fixedStep)
    {
        if (!state.Activities.IsActive)
            return;

        switch (state.Activities.Kind)
        {
            case ActivityKind.Study:
                AdvanceStudy(fixedStep);
                break;
            case ActivityKind.FactionWork:
                AdvanceFactionWork(fixedStep);
                break;
            case ActivityKind.CompanyWork:
                AdvanceCompanyWork(fixedStep);
                break;
            case ActivityKind.Crime:
                AdvanceCrime(fixedStep);
                break;
            default:
                throw new InvalidOperationException($"Unsupported activity kind '{state.Activities.Kind}'.");
        }
    }

    private void AdvanceStudy(TimeSpan fixedStep)
    {
        var course = state.Content.FindCourse(state.Activities.CourseId);
        var facility = state.Content.FindFacility(state.Activities.FacilityId);
        if (course is null || facility is null)
            throw new InvalidOperationException("The active course definition is unavailable.");

        var cost = ActivityFormulas.CalculateCourseCost(course, facility, fixedStep, state.Balance);
        if (cost > state.Player.Money)
        {
            StopActivity(ActivityStopReason.InsufficientFunds);
            return;
        }

        var modifiers = state.GetAugmentationModifiers();
        var seconds = fixedStep.TotalSeconds;
        var gains = ActivityFormulas.CalculateCourseExperiencePerSecond(
            course,
            facility,
            state.Activities.Mode,
            state.Balance,
            modifiers)
            .ToDictionary(pair => pair.Key, pair => pair.Value * seconds, StringComparer.Ordinal)
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        state.Player.Money -= cost;
        state.Activities.AdvanceElapsed(fixedStep);
        state.Activities.AddMoneySpent(cost);
        foreach (var (skillId, amount) in gains)
            state.Activities.AddExperience(skillId, amount);
        AwardSkillExperience(gains);
    }

    private void AdvanceFactionWork(TimeSpan fixedStep)
    {
        var faction = state.Content.FindFaction(state.Activities.FactionId);
        if (faction is null)
            throw new InvalidOperationException("The active faction definition is unavailable.");
        if (!state.Factions.IsJoined(faction.Id))
            throw new InvalidOperationException("The active faction work requires faction membership.");
        if (state.Activities.WorkKind != FactionWorkKind.Hacking)
            throw new InvalidOperationException("Only hacking faction work is supported.");

        var modifiers = state.GetAugmentationModifiers();
        var rates = FactionFormulas.CalculateWorkRates(
            state.GetHackingLevel(),
            state.Factions.GetFavor(faction.Id),
            state.Activities.Mode,
            state.Balance,
            modifiers);
        var seconds = fixedStep.TotalSeconds;
        var experience = rates.HackingExperiencePerSecond * seconds;
        var reputation = rates.ReputationPerSecond * seconds;
        var gains = ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, experience);

        state.Factions.AddReputation(faction.Id, reputation);
        state.Activities.AdvanceElapsed(fixedStep);
        state.Activities.AddFactionReputation(reputation);
        state.Activities.AddExperience(SkillIds.Hacking, experience);
        AwardSkillExperience(gains);
    }

    private void AdvanceCompanyWork(TimeSpan fixedStep)
    {
        var company = state.Content.FindCompany(state.Activities.CompanyId);
        if (company is null)
            throw new InvalidOperationException("The active company definition is unavailable.");
        if (!state.Companies.IsEmployedAt(company.Id))
            throw new InvalidOperationException("The active company work requires employment.");
        var rank = CompanyRules.FindRank(company, state.Companies.EmployedRankId);
        if (rank is null)
            throw new InvalidOperationException("The active company rank is unavailable.");

        if (!string.Equals(state.Activities.RankId, rank.Id, StringComparison.OrdinalIgnoreCase))
            state.Activities.SetRank(rank.Id);

        var modifiers = state.GetAugmentationModifiers();
        var rewardFactor = ActivityFormulas.RewardFactor(state.Activities.Mode, state.Balance);
        var seconds = fixedStep.Ticks / (decimal)TimeSpan.TicksPerSecond;
        var salary = decimal.Round(
            rank.SalaryPerSecond * seconds * (decimal)rewardFactor,
            6,
            MidpointRounding.ToZero);
        var reputation = rank.ReputationPerSecond * fixedStep.TotalSeconds * rewardFactor;
        var gains = ActivityFormulas.CalculateRewardExperience(rank.ExperiencePerSecond, rewardFactor, modifiers)
            .ToDictionary(pair => pair.Key, pair => pair.Value * fixedStep.TotalSeconds, StringComparer.Ordinal)
            .ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

        state.Player.Money += salary;
        state.Companies.AddReputation(company.Id, reputation);
        state.Activities.AdvanceElapsed(fixedStep);
        state.Activities.AddMoneyEarned(salary);
        state.Activities.AddCompanyReputation(reputation);
        foreach (var (skillId, amount) in gains)
            state.Activities.AddExperience(skillId, amount);
        AwardSkillExperience(gains);

        while (true)
        {
            var rankIndex = CompanyRules.FindRankIndex(company, state.Companies.EmployedRankId);
            if (rankIndex < 0 || rankIndex >= company.Ranks.Length - 1)
                break;
            var next = company.Ranks[rankIndex + 1];
            if (!CompanyRules.MeetsRankRequirements(state, company, next))
                break;
            var previous = company.Ranks[rankIndex];
            state.Companies.Promote(next.Id);
            state.Activities.SetRank(next.Id);
            Emit(new CompanyPromoted(company.Id, previous.Id, next.Id));
        }
    }

    private void AdvanceCrime(TimeSpan fixedStep)
    {
        var crime = state.Content.FindCrime(state.Activities.CrimeId);
        if (crime is null)
            throw new InvalidOperationException("The active crime definition is unavailable.");

        var previousElapsed = state.Activities.Elapsed;
        state.Activities.AdvanceElapsed(fixedStep);
        var newElapsed = previousElapsed + fixedStep;
        var previousCompletions = previousElapsed.Ticks / crime.Duration.Ticks;
        var newCompletions = newElapsed.Ticks / crime.Duration.Ticks;
        if (newCompletions <= previousCompletions)
            return;

        var modifiers = state.GetAugmentationModifiers();
        var rewardFactor = ActivityFormulas.RewardFactor(state.Activities.Mode, state.Balance);
        for (var completion = previousCompletions; completion < newCompletions; completion++)
        {
            var success = state.Random.NextDouble() < crime.SuccessChance;
            var money = success
                ? decimal.Round(crime.MoneyReward * (decimal)rewardFactor, 2, MidpointRounding.ToZero)
                : 0m;
            var gains = ActivityFormulas.CalculateRewardExperience(
                success ? crime.SuccessExperience : crime.FailureExperience,
                rewardFactor,
                modifiers);
            if (money > 0m)
            {
                state.Player.Money += money;
                state.Activities.AddMoneyEarned(money);
            }
            foreach (var (skillId, amount) in gains)
                state.Activities.AddExperience(skillId, amount);
            Emit(new CrimeCompleted(crime.Id, success, money, gains));
            AwardSkillExperience(gains);
        }
    }

    private void StopActivity(ActivityStopReason reason)
    {
        var stopped = new ActivityStopped(
            state.Activities.Kind,
            state.Activities.CourseId,
            state.Activities.FacilityId,
            reason,
            state.Activities.FactionId,
            state.Activities.WorkKind,
            state.Activities.CompanyId,
            state.Activities.RankId,
            state.Activities.CrimeId);
        state.Activities.Stop();
        Emit(stopped);
    }

    private FacilityDefinition? FindCheapestFacility(CourseDefinition course) =>
        state.Content.Facilities
            .Where(facility => IsFacilityAllowed(course, facility))
            .OrderBy(facility => ActivityFormulas.CalculateCourseCost(
                course,
                facility,
                TimeSpan.FromSeconds(1),
                state.Balance))
            .FirstOrDefault();

    private static bool IsFacilityAllowed(CourseDefinition course, FacilityDefinition facility) =>
        course.AllowedFacilityIds.IsDefaultOrEmpty ||
        course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase);
}
