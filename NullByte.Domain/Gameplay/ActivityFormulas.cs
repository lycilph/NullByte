using NullByte.Domain.Activities;
using NullByte.Domain.Players;

namespace NullByte.Domain.Gameplay;

/// <summary>Calculates activity rewards using the shared balance and player-skill rules.</summary>
public sealed class ActivityFormulas
{
    private readonly BalanceConfig balance;
    private readonly SkillFormulas skills;

    public ActivityFormulas(BalanceConfig balance, SkillFormulas skills)
    {
        this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
        this.skills = skills ?? throw new ArgumentNullException(nameof(skills));
    }

    public double RewardFactor(ActivityMode mode) => mode switch
    {
        ActivityMode.Focused => 1,
        ActivityMode.Background when IsRewardFactor(balance.UnfocusedRewardFactor) => balance.UnfocusedRewardFactor,
        ActivityMode.Background => throw new InvalidOperationException("The background reward factor must be finite and between zero and one."),
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };

    public double CrimeChance(CrimeDefinition crime, PlayerSkills playerSkills)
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
        return Math.Clamp(weighted / (crime.Difficulty * balance.CrimeSkillDivisor), 0, 1);
    }

    public double JobReputationPerSecond(JobRankDefinition rank, PlayerSkills playerSkills)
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
        return rank.ReputationPerSecond * effectiveLevel / balance.JobReputationSkillDivisor * balance.JobReputationMultiplier;
    }

    public double CrimeExperienceFactor(bool succeeded, ActivityMode mode) =>
        balance.CrimeExperienceMultiplier * RewardFactor(mode) *
        (succeeded ? 1 : balance.CrimeFailureExperienceFactor);

    public double CrimeMoney(decimal reward, ActivityMode mode) =>
        (double)reward * balance.CrimeMoneyMultiplier * RewardFactor(mode);

    public double ClassExperience(double rate, ActivityMode mode) =>
        rate * balance.ClassExperienceMultiplier * RewardFactor(mode);

    public decimal ClassCost(decimal rate, decimal facilityMultiplier, TimeSpan elapsed) =>
        rate * facilityMultiplier * (decimal)balance.ClassCostMultiplier * (decimal)elapsed.TotalSeconds;

    public double JobExperience(double rate, ActivityMode mode) =>
        rate * balance.JobExperienceMultiplier * RewardFactor(mode);

    public double JobSalary(double rate, ActivityMode mode) =>
        rate * balance.JobSalaryMultiplier * RewardFactor(mode);

    private static bool IsRewardFactor(double value) => double.IsFinite(value) && value >= 0 && value <= 1;
}
