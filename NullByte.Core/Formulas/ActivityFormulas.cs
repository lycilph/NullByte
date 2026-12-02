using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Domain.Progression;

namespace NullByte.Core.Formulas;

/// <remarks>
/// This class holds no game state. Not being focused reduces what an activity
/// <em>gives</em> (experience, salary and reputation), never what it
/// <em>costs</em>.
/// </remarks>
public sealed class ActivityFormulas
{
    private readonly BalanceConfig balance;
    private readonly SkillFormulas skillFormulas;
    private readonly IModifierSource modifiers;

    public ActivityFormulas(BalanceConfig balance, IModifierSource? modifiers = null)
    {
        this.balance = balance
            ?? throw new ArgumentNullException(nameof(balance));

        this.modifiers = modifiers ?? PlayerModifiers.None;
        skillFormulas = new SkillFormulas(balance, this.modifiers);
    }

    /// <summary>Calculates the current rates of an activity using the player's current skills.</summary>
    public ActivityRates CalculateRates(Activity activity, PlayerSkills skills)
    {
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(skills);

        return activity switch
        {
            JobActivity job => CalculateJobRates(job.Rank, skills, job.Mode),
            FactionWorkActivity work => CalculateFactionWorkRates(work.Kind, skills, work.Favor, work.Mode),
            _ => CalculateRates(activity)
        };
    }

    /// <summary>Calculates the current rates of an activity without player-dependent job rewards.</summary>
    public ActivityRates CalculateRates(Activity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        return activity switch
        {
            ClassActivity classActivity => CalculateClassRates(classActivity.Course, classActivity.Facility, classActivity.Mode),
            JobActivity => throw new InvalidOperationException("Job rates require the player's current skills."),
            FactionWorkActivity => throw new InvalidOperationException("Faction work rates require the player's current skills."),
            CrimeActivity => throw new NotSupportedException("A crime has no constant rates: it pays when an attempt ends."),
            _ => throw new NotSupportedException($"Unknown activity type {activity.GetType().Name}.")
        };
    }

    /// <summary>Calculates the rates of taking a course at a facility.</summary>
    public ActivityRates CalculateClassRates(Course course, TrainingFacility facility, ActivityMode mode)
    {
        ArgumentNullException.ThrowIfNull(course);
        ArgumentNullException.ThrowIfNull(facility);

        var cost = course.CostPerSecond * facility.CostMultiplier * balance.ClassCostMultiplier;

        // Free courses remain available at every facility, but facility upgrades only
        // improve paid courses. Global balance and activity-mode factors still apply.
        var facilityExperienceMultiplier = course.CostPerSecond > 0
            ? facility.ExperienceMultiplier
            : 1.0;

        var experienceFactor =
            facilityExperienceMultiplier
            * balance.ClassExperienceMultiplier
            * CalculateRewardFactor(mode);

        var experience = course.ExperiencePerSecond.ToDictionary(
            skill => skill.Key,
            skill => skill.Value * experienceFactor * modifiers.Get(ModifierKinds.Experience(skill.Key)));

        return new ActivityRates(-cost, experience);
    }

    /// <summary>Calculates the rates of working at a rank. Salary, experience and reputation are all rewards.</summary>
    public ActivityRates CalculateJobRates(JobRank rank, PlayerSkills skills, ActivityMode mode)
    {
        ArgumentNullException.ThrowIfNull(rank);
        ArgumentNullException.ThrowIfNull(skills);

        var reward = CalculateRewardFactor(mode);

        var experience = rank.ExperiencePerSecond.ToDictionary(
            skill => skill.Key,
            skill => skill.Value * balance.JobExperienceMultiplier * reward * modifiers.Get(ModifierKinds.Experience(skill.Key)));

        if (rank.ReputationWeights.Count == 0 || rank.ReputationWeights.Values.Any(weight => !double.IsFinite(weight) || weight < 0)
            || rank.ReputationWeights.Values.Sum() <= 0)
            throw new InvalidOperationException($"The rank '{rank.Title}' has invalid reputation weights.");

        var totalWeight = rank.ReputationWeights.Values.Sum();
        var weightedSkillLevel = rank.ReputationWeights.Sum(entry => entry.Value * GetLevel(skills, entry.Key)) / totalWeight;
        if (!double.IsFinite(balance.JobReputationSkillDivisor) || balance.JobReputationSkillDivisor <= 0)
            throw new InvalidOperationException("Job reputation skill divisor must be finite and positive.");

        var effectiveSkillLevel = Math.Max(weightedSkillLevel, rank.ReputationSkillFloor);
        var reputationSkillFactor = effectiveSkillLevel / balance.JobReputationSkillDivisor;

        return new ActivityRates(
            rank.SalaryPerSecond * balance.JobSalaryMultiplier * modifiers.Get(ModifierKind.JobSalary) * reward,
            experience,
            rank.ReputationPerSecond * reputationSkillFactor * balance.JobReputationMultiplier * modifiers.Get(ModifierKind.JobReputation) * reward);
    }

    // The skills each kind of faction work trains, and that decide how much reputation it earns. Each set adds up to one.
    private static readonly IReadOnlyDictionary<FactionWorkKind, IReadOnlyDictionary<SkillKind, double>> FactionWorkWeights =
        new Dictionary<FactionWorkKind, IReadOnlyDictionary<SkillKind, double>>
        {
            [FactionWorkKind.Hacking] = new Dictionary<SkillKind, double>
            {
                [SkillKind.Hacking] = 1.0
            },
            [FactionWorkKind.Field] = new Dictionary<SkillKind, double>
            {
                [SkillKind.Hacking] = 0.1,
                [SkillKind.Strength] = 0.1,
                [SkillKind.Defense] = 0.1,
                [SkillKind.Dexterity] = 0.1,
                [SkillKind.Agility] = 0.1,
                [SkillKind.Charisma] = 0.5
            },
            [FactionWorkKind.Security] = new Dictionary<SkillKind, double>
            {
                [SkillKind.Hacking] = 0.1,
                [SkillKind.Strength] = 0.2,
                [SkillKind.Defense] = 0.2,
                [SkillKind.Dexterity] = 0.2,
                [SkillKind.Agility] = 0.2,
                [SkillKind.Charisma] = 0.1
            }
        };

    /// <summary>
    /// Calculates the rates of working for a faction. It pays no money: it earns reputation, more of it
    /// the better the skills the work uses, and the more favor the player has with the faction.
    /// </summary>
    public ActivityRates CalculateFactionWorkRates(FactionWorkKind kind, PlayerSkills skills, double favor, ActivityMode mode)
    {
        ArgumentNullException.ThrowIfNull(skills);

        if (!FactionWorkWeights.TryGetValue(kind, out var weights))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of faction work.");

        if (!double.IsFinite(favor) || favor < 0)
            throw new ArgumentOutOfRangeException(nameof(favor), favor, "Favor must be finite and non-negative.");

        if (!double.IsFinite(balance.FactionReputationSkillDivisor) || balance.FactionReputationSkillDivisor <= 0)
            throw new InvalidOperationException("Faction reputation skill divisor must be finite and positive.");

        var reward = CalculateRewardFactor(mode);
        var weightedSkillLevel = weights.Sum(entry => entry.Value * GetLevel(skills, entry.Key));

        var kindFactor = kind switch
        {
            FactionWorkKind.Hacking => 1.0,
            FactionWorkKind.Field => balance.FactionFieldWorkFactor,
            _ => balance.FactionSecurityWorkFactor
        };

        var favorFactor = 1.0 + favor * balance.FavorReputationBonusPerPoint;

        var reputation =
            balance.FactionWorkReputationPerSecond
            * (weightedSkillLevel / balance.FactionReputationSkillDivisor)
            * kindFactor
            * favorFactor
            * balance.FactionReputationMultiplier
            * modifiers.Get(ModifierKind.FactionReputation)
            * reward;

        var experience = weights.ToDictionary(
            entry => entry.Key,
            entry => entry.Value * balance.FactionWorkExperiencePerSecond * reward * modifiers.Get(ModifierKinds.Experience(entry.Key)));

        return new ActivityRates(0, experience, reputation);
    }

    /// <summary>
    /// Calculates crime success chance from the sum of each relevant skill level multiplied
    /// by its crime-specific weight, divided by crime difficulty and the configured skill
    /// divisor. Whether the player is focused makes no difference.
    /// </summary>
    public double CalculateCrimeSuccessChance(Crime crime, PlayerSkills skills)
    {
        ArgumentNullException.ThrowIfNull(crime);
        ArgumentNullException.ThrowIfNull(skills);

        if (crime.SuccessWeights.Count == 0
            || crime.SuccessWeights.Values.Any(weight => weight < 0)
            || crime.SuccessWeights.Values.Sum() <= 0)
            throw new InvalidOperationException($"The crime '{crime.Name}' has invalid success weights.");

        var weightedSkill = crime.SuccessWeights.Sum(entry => entry.Value * GetLevel(skills, entry.Key));

        return Math.Clamp(weightedSkill / (crime.Difficulty * balance.CrimeSkillDivisor) * modifiers.Get(ModifierKind.CrimeSuccess), 0.0, 1.0);
    }

    /// <summary>
    /// Calculates what one attempt at a crime gives. A failed attempt pays no money and only
    /// part of the experience; not being focused reduces everything that is given.
    /// </summary>
    public CrimeRewards CalculateCrimeRewards(Crime crime, ActivityMode mode, bool succeeded)
    {
        ArgumentNullException.ThrowIfNull(crime);

        var reward = CalculateRewardFactor(mode);
        var experienceFactor = balance.CrimeExperienceMultiplier * reward * (succeeded ? 1.0 : balance.CrimeFailureExperienceFactor);

        var experience = crime.Experience.ToDictionary(
            skill => skill.Key,
            skill => skill.Value * experienceFactor * modifiers.Get(ModifierKinds.Experience(skill.Key)));

        var money = succeeded ? crime.Money * balance.CrimeMoneyMultiplier * modifiers.Get(ModifierKind.CrimeMoney) * reward : 0.0;

        return new CrimeRewards(money, experience);
    }

    /// <summary>Gets whether the player has the skill levels and reputation a rank asks for.</summary>
    public bool MeetsRequirements(JobRank rank, PlayerSkills skills, double reputation)
    {
        ArgumentNullException.ThrowIfNull(rank);
        ArgumentNullException.ThrowIfNull(skills);

        if (reputation < rank.RequiredReputation)
            return false;

        foreach (var (skill, level) in rank.RequiredLevels)
        {
            if (GetLevel(skills, skill) < level)
                return false;
        }

        return true;
    }

    /// <summary>Lists what the player still lacks for a rank. Empty if they qualify.</summary>
    public IReadOnlyList<UnmetRequirement> GetUnmetRequirements(JobRank rank, PlayerSkills skills, double reputation)
    {
        ArgumentNullException.ThrowIfNull(rank);
        ArgumentNullException.ThrowIfNull(skills);

        var unmet = new List<UnmetRequirement>();

        foreach (var (skill, level) in rank.RequiredLevels.OrderBy(entry => entry.Key))
        {
            var current = GetLevel(skills, skill);

            if (current < level)
                unmet.Add(new UnmetRequirement($"{skill.ToString().ToLowerInvariant()} level", level, current));
        }

        if (reputation < rank.RequiredReputation)
            unmet.Add(new UnmetRequirement("reputation", rank.RequiredReputation, reputation));

        return unmet;
    }

    /// <summary>
    /// Finds the highest rank of a career the player qualifies for.
    /// </summary>
    /// <returns>Its index, or -1 if the player does not even qualify for the entry rank.</returns>
    public int FindHighestQualifyingRank(CareerPath career, PlayerSkills skills, double reputation)
    {
        ArgumentNullException.ThrowIfNull(career);

        // Each rank asks for at least as much as the one before (the loader checks), so qualifying is a prefix.
        var highest = -1;

        for (var i = 0; i < career.Ranks.Count && MeetsRequirements(career.Ranks[i], skills, reputation); i++)
            highest = i;

        return highest;
    }

    private int GetLevel(PlayerSkills skills, SkillKind skill)
        => skillFormulas.CalculateLevel(skill, skills.GetExperience(skill));

    /// <summary>Gets the share of its rewards an activity gives in a mode.</summary>
    public double CalculateRewardFactor(ActivityMode mode) => mode switch
    {
        ActivityMode.Focused => 1.0,
        ActivityMode.Background => balance.UnfocusedRewardFactor,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown activity mode.")
    };
}