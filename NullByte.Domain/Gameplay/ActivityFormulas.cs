using NullByte.Domain.Activities;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Domain.Gameplay;

/// <summary>Calculates activity rewards using the shared balance and player-skill rules.</summary>
public sealed class ActivityFormulas
{
    private readonly BalanceConfig balance;
    private readonly SkillFormulas skills;
    private readonly AugmentationModifiers modifiers;

    public ActivityFormulas(BalanceConfig balance, SkillFormulas skills, AugmentationModifiers? modifiers = null)
    {
        this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
        this.skills = skills ?? throw new ArgumentNullException(nameof(skills));
        this.modifiers = modifiers ?? AugmentationModifiers.Neutral;
    }

    public double RewardFactor(ActivityMode mode) => mode switch
    {
        ActivityMode.Focused => 1,
        ActivityMode.Background when IsRewardFactor(balance.UnfocusedRewardFactor) => balance.UnfocusedRewardFactor,
        ActivityMode.Background => throw new InvalidOperationException("The background reward factor must be finite and between zero and one."),
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    public double CrimeChance(Crime crime, PlayerSkills playerSkills)
    {
        ArgumentNullException.ThrowIfNull(crime);
        ArgumentNullException.ThrowIfNull(playerSkills);
        if (!double.IsFinite(crime.Difficulty) || crime.Difficulty <= 0 ||
            !double.IsFinite(balance.CrimeSkillDivisor) || balance.CrimeSkillDivisor <= 0 ||
            crime.SuccessWeights.Count == 0 || crime.SuccessWeights.Values.Any(weight => weight < 0))
        {
            throw new InvalidOperationException($"The crime '{crime.Id}' has invalid success settings.");
        }

        var totalWeight = crime.SuccessWeights.Values.Sum();
        if (!double.IsFinite(totalWeight) || totalWeight <= 0)
        {
            throw new InvalidOperationException($"The crime '{crime.Id}' has no positive skill weights.");
        }

        var weighted = crime.SuccessWeights.Sum(item =>
            item.Value * skills.CalculateLevel(item.Key, playerSkills.GetExperience(item.Key)));
        return Math.Clamp(weighted / (crime.Difficulty * balance.CrimeSkillDivisor)
            * modifiers.Get(AugmentationEffectKind.CrimeSuccess), 0, 1);
    }

    public double JobReputationPerSecond(JobRank rank, PlayerSkills playerSkills)
    {
        ArgumentNullException.ThrowIfNull(rank);
        ArgumentNullException.ThrowIfNull(playerSkills);
        if (!double.IsFinite(balance.JobReputationSkillDivisor) || balance.JobReputationSkillDivisor <= 0)
        {
            throw new InvalidOperationException("The job reputation skill divisor must be finite and positive.");
        }

        var totalWeight = rank.ReputationWeights.Values.Sum();
        if (!double.IsFinite(totalWeight) || totalWeight <= 0 || rank.ReputationWeights.Values.Any(weight => weight < 0))
        {
            throw new InvalidOperationException($"The rank '{rank.Title}' has invalid reputation weights.");
        }

        var weightedLevel = rank.ReputationWeights.Sum(item =>
            item.Value * skills.CalculateLevel(item.Key, playerSkills.GetExperience(item.Key))) / totalWeight;
        var effectiveLevel = Math.Max(weightedLevel, rank.ReputationSkillFloor);
        return rank.ReputationPerSecond * effectiveLevel / balance.JobReputationSkillDivisor * balance.JobReputationMultiplier
            * modifiers.Get(AugmentationEffectKind.JobReputation);
    }

    public double CrimeExperienceFactor(bool succeeded, ActivityMode mode) =>
        balance.CrimeExperienceMultiplier * RewardFactor(mode) *
        (succeeded ? 1 : balance.CrimeFailureExperienceFactor);

    public double CrimeMoney(decimal reward, ActivityMode mode) =>
        (double)reward * balance.CrimeMoneyMultiplier * modifiers.Get(AugmentationEffectKind.CrimeMoney) * RewardFactor(mode);

    public double ClassExperience(double rate, ActivityMode mode) =>
        rate * balance.ClassExperienceMultiplier * RewardFactor(mode);

    public decimal ClassCost(decimal rate, decimal facilityMultiplier, TimeSpan elapsed) =>
        rate * facilityMultiplier * (decimal)balance.ClassCostMultiplier * (decimal)elapsed.TotalSeconds;

    public double JobExperience(double rate, ActivityMode mode) =>
        rate * balance.JobExperienceMultiplier * RewardFactor(mode);

    public double JobSalary(double rate, ActivityMode mode) =>
        rate * balance.JobSalaryMultiplier * modifiers.Get(AugmentationEffectKind.JobSalary) * RewardFactor(mode);


    private static readonly IReadOnlyDictionary<FactionWorkKind, IReadOnlyDictionary<SkillKind, double>> FactionWorkWeights =
        new Dictionary<FactionWorkKind, IReadOnlyDictionary<SkillKind, double>>
        {
            [FactionWorkKind.Hacking] = new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 1.0 },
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

    /// <summary>The skills a kind of faction work trains.</summary>
    public static IReadOnlyCollection<SkillKind> FactionWorkSkills(FactionWorkKind kind) =>
        FactionWorkWeights.TryGetValue(kind, out var weights)
            ? weights.Keys.ToArray()
            : throw new ArgumentOutOfRangeException(nameof(kind));

    public (double ReputationPerSecond, IReadOnlyDictionary<SkillKind, double> ExperiencePerSecond)
        FactionWorkRates(FactionWorkKind kind, PlayerSkills playerSkills, double favor, ActivityMode mode)
    {
        ArgumentNullException.ThrowIfNull(playerSkills);
        if (!FactionWorkWeights.TryGetValue(kind, out var weights))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (!double.IsFinite(favor) || favor < 0)
            throw new ArgumentOutOfRangeException(nameof(favor));
        if (!double.IsFinite(balance.FactionReputationSkillDivisor) || balance.FactionReputationSkillDivisor <= 0)
            throw new InvalidOperationException("Faction reputation skill divisor must be finite and positive.");

        var weightedLevel = weights.Sum(entry =>
            entry.Value * skills.CalculateLevel(entry.Key, playerSkills.GetExperience(entry.Key)));
        var workFactor = kind switch
        {
            FactionWorkKind.Hacking => 1.0,
            FactionWorkKind.Field => balance.FactionFieldWorkFactor,
            FactionWorkKind.Security => balance.FactionSecurityWorkFactor,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var reward = RewardFactor(mode);
        var reputation = balance.FactionWorkReputationPerSecond
            * weightedLevel / balance.FactionReputationSkillDivisor
            * workFactor
            * (1.0 + favor * balance.FavorReputationBonusPerPoint)
            * balance.FactionReputationMultiplier
            * modifiers.Get(AugmentationEffectKind.FactionReputation)
            * reward;
        var experience = weights.ToDictionary(
            entry => entry.Key,
            entry => skills.ApplyExperienceModifier(entry.Key, entry.Value * balance.FactionWorkExperiencePerSecond * reward));
        return (reputation, experience);
    }

    public double ApplySkillExperience(SkillKind skill, double amount) => skills.ApplyExperienceModifier(skill, amount);

    private static bool IsRewardFactor(double value) => double.IsFinite(value) && value >= 0 && value <= 1;
}
