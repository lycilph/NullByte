using NullByte.Domain.Activities;
using NullByte.Domain.Facts;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Progression;

namespace NullByte.Domain.Simulation;

/// <summary>Coordinates domain simulation for one fixed-duration step.</summary>
public sealed class GameSimulation : IGameSimulation
{
    private readonly BotnetFormulas botnetFormulas;
    private readonly ActivityFormulas activityFormulas;
    private readonly Func<double> random;
    private readonly SkillFormulas skillFormulas;
    private readonly ActivityCatalog activityCatalog;

    public GameSimulation(BotnetFormulas botnetFormulas, BalanceConfig balance, Func<double> random, ActivityCatalog activityCatalog, AugmentationModifiers? augmentationModifiers = null)
    {
        this.botnetFormulas = botnetFormulas ?? throw new ArgumentNullException(nameof(botnetFormulas));
        ArgumentNullException.ThrowIfNull(balance);
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        skillFormulas = new SkillFormulas(balance, augmentationModifiers);
        activityFormulas = new ActivityFormulas(balance, skillFormulas, augmentationModifiers);
        this.activityCatalog = activityCatalog ?? throw new ArgumentNullException(nameof(activityCatalog));
    }

    public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (elapsedTime <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsedTime), "Simulation duration must be positive.");

        List<IGameFact> facts = [];
        AdvanceActivity(state, elapsedTime, facts);
        // Botnet is deliberately self-contained: it emits no progression facts or narrative events.
        if (state.Botnet.NodeCount == 0) return facts;

        var earned = botnetFormulas.CalculateTotalProduction(state.Botnet) * elapsedTime.TotalSeconds;
        if (!double.IsFinite(earned) || earned < 0)
            throw new InvalidOperationException("Botnet production produced an invalid earnings amount.");

        if (earned > 0)
        {
            var remainingMoneyCapacity = decimal.MaxValue - state.Player.Money;
            decimal playerEarnings;
            try
            {
                playerEarnings = checked((decimal)earned);
            }
            catch (OverflowException)
            {
                playerEarnings = remainingMoneyCapacity;
            }

            if (playerEarnings > remainingMoneyCapacity)
                playerEarnings = remainingMoneyCapacity;

            // Validate and record lifetime earnings first. Player earnings are capped above,
            // so the following decimal addition cannot overflow after the botnet has changed.
            state.Botnet.RecordEarnings(earned);
            state.Player.AddMoney(playerEarnings);
        }

        // Passive income is a direct state update, not a progression or narrative trigger.
        return facts;
    }

    private void AdvanceActivity(GameState state, TimeSpan elapsed, ICollection<IGameFact> facts)
    {
        var activity = state.Activities.Current;
        if (activity is null) return;
        var catalog = activityCatalog;
        var factor = activityFormulas.RewardFactor(activity.Mode);
        var seconds = elapsed.TotalSeconds;
        if (activity.Kind is ActivityKind.Study or ActivityKind.Training)
        {
            var course = catalog.Courses.FirstOrDefault(x => x.Id == activity.DefinitionId);
            var facility = catalog.Facilities.FirstOrDefault(x => x.Id == activity.FacilityId);
            if (course is null || facility is null) throw new InvalidOperationException("The active course definition is unavailable.");
            var cost = activityFormulas.ClassCost(course.CostPerSecond, facility.CostMultiplier, elapsed);
            if (!state.Player.TrySubtractMoney(cost)) { state.Activities.Stop(); return; }
            var gained = 0d;
            foreach (var (skill, rate) in course.ExperiencePerSecond)
            { var facilityFactor = course.CostPerSecond > 0 ? facility.ExperienceMultiplier : 1; var amount = activityFormulas.ApplySkillExperience(skill, activityFormulas.ClassExperience(rate * facilityFactor, activity.Mode) * seconds); state.Player.Skills.AddExperience(skill, amount); gained += amount; }
            activity.Advance(elapsed, money: -(double)cost, xp: gained);
        }
        else if (activity.Kind == ActivityKind.Work)
        {
            var (company, career, rank) = FindRank(catalog, activity);
            var reputation = activityFormulas.JobReputationPerSecond(rank, state.Player.Skills) * factor * seconds;
            var expTotal = 0d;
            foreach (var (skill, rate) in rank.ExperiencePerSecond) { var amount = activityFormulas.ApplySkillExperience(skill, activityFormulas.JobExperience(rate, activity.Mode) * seconds); state.Player.Skills.AddExperience(skill, amount); expTotal += amount; }
            var salary = activityFormulas.JobSalary(rank.SalaryPerSecond, activity.Mode) * seconds;
            state.Player.AddMoney((decimal)salary);
            state.Employment.AddReputation(company.Id, reputation);
            activity.Advance(elapsed, money: salary, xp: expTotal);
            var next = career.Ranks.Skip(activity.RankIndex + 1).TakeWhile(r => r.RequiredReputation <= state.Employment.GetReputation(company.Id) && r.RequiredLevels.All(q => skillFormulas.CalculateLevel(q.Key, state.Player.Skills.GetExperience(q.Key)) >= q.Value)).Count();
            if (next > 0) { activity.Promote(next); state.Employment.SetJob(company.Id, career.Id, activity.RankIndex); }
        }
        else if (activity.Kind == ActivityKind.FactionWork)
        {
            if (activity.FactionWorkKind is not { } workKind)
                throw new InvalidOperationException("Faction work is missing its work kind.");
            var rates = activityFormulas.FactionWorkRates(workKind, state.Player.Skills, activity.FactionFavorAtStart, activity.Mode);
            var reputation = rates.ReputationPerSecond * seconds;
            var experienceTotal = 0d;
            foreach (var (skill, rate) in rates.ExperiencePerSecond)
            {
                var amount = rate * seconds;
                state.Player.Skills.AddExperience(skill, amount);
                experienceTotal += amount;
            }
            state.Factions.AddReputation(activity.DefinitionId, reputation);
            activity.Advance(elapsed, xp: experienceTotal);
        }
        else if (activity.Kind == ActivityKind.Crime)
        {
            var crime = catalog.Crimes.First(x => x.Id == activity.DefinitionId);
            var cycle = activity.CycleSeconds + seconds; var attempts = 0; var successes = 0; var money = 0d; var xp = 0d; var elapsedSpent = seconds;
            while (cycle >= crime.DurationSeconds)
            {
                cycle -= crime.DurationSeconds; attempts++;
                var won = random() < activityFormulas.CrimeChance(crime, state.Player.Skills);
                decimal rewardAmount = 0m;
                if (won)
                {
                    successes++;
                    var reward = activityFormulas.CrimeMoney(crime.Reward, activity.Mode);
                    rewardAmount = (decimal)reward;
                    state.Player.AddMoney(rewardAmount);
                    money += reward;
                }
                facts.Add(new CrimeAttemptResolvedFact(crime.Id, won, rewardAmount));
                foreach (var (skill, rate) in crime.Experience) { var amount = activityFormulas.ApplySkillExperience(skill, rate * activityFormulas.CrimeExperienceFactor(won, activity.Mode)); state.Player.Skills.AddExperience(skill, amount); xp += amount; }
                if (!activity.Repeat) { elapsedSpent = seconds - cycle; cycle = 0; state.Activities.Complete(); break; }
            }
            activity.Advance(TimeSpan.FromSeconds(elapsedSpent), cycle, money, xp, attempts, successes);
        }
    }

    private static (CompanyDefinition Company, CareerDefinition Career, JobRankDefinition Rank) FindRank(ActivityCatalog catalog, Activity activity)
    {
        var company = catalog.Companies.First(x => x.Id == activity.CompanyId);
        var career = company.Careers.First(x => x.Id == activity.CareerId);
        return (company, career, career.Ranks[activity.RankIndex]);
    }
}
