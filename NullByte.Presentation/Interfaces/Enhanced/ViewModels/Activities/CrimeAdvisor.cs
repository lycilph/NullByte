using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public enum CrimeRisk
{
    Low,
    Medium,
    High
}

public sealed record CrimeWeakSpot(
    string SkillId,
    double Score,
    double Weight,
    double RemainingExperience);

public static class CrimeAdvisor
{
    public static CrimeRisk Risk(double successChance) =>
        successChance >= 0.5d
            ? CrimeRisk.Low
            : successChance >= 0.15d
                ? CrimeRisk.Medium
                : CrimeRisk.High;

    public static string RiskLabel(double successChance) =>
        Risk(successChance) switch
        {
            CrimeRisk.Low => "Low risk",
            CrimeRisk.Medium => "Medium risk",
            _ => "High risk"
        };

    public static double AveragePayoutPerSecond(CrimeQueryResult crime)
    {
        ArgumentNullException.ThrowIfNull(crime);
        if (crime.Duration <= TimeSpan.Zero)
            return 0d;

        return crime.SuccessChance * (double)crime.MoneyReward / crime.Duration.TotalSeconds;
    }

    public static IReadOnlyList<CrimeQueryResult> Sort(IEnumerable<CrimeQueryResult> crimes)
    {
        ArgumentNullException.ThrowIfNull(crimes);
        return crimes
            .OrderByDescending(AveragePayoutPerSecond)
            .ThenBy(crime => crime.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(crime => crime.Id, StringComparer.Ordinal)
            .ToArray();
    }

    public static CrimeWeakSpot? FindWeakSpot(
        CrimeQueryResult crime,
        IReadOnlyDictionary<string, SkillView> skills)
    {
        ArgumentNullException.ThrowIfNull(crime);
        ArgumentNullException.ThrowIfNull(skills);
        if (crime.SuccessChance >= 1d)
            return null;

        CrimeWeakSpot? best = null;
        var bestOrder = int.MaxValue;
        foreach (var (skillId, weight) in crime.SuccessWeights)
        {
            if (!double.IsFinite(weight) || weight <= 0d)
                continue;
            if (!skills.TryGetValue(skillId, out var skill) || skill is null)
                continue;

            var remaining = skill.ExperienceForNextLevel - skill.Experience;
            if (!double.IsFinite(remaining) || remaining <= 0d)
                continue;

            var score = weight / remaining;
            if (!double.IsFinite(score) || score <= 0d)
                continue;

            var order = SkillOrder(skillId);
            var isBetter = best is null ||
                score > best.Score ||
                (score == best.Score &&
                    (weight > best.Weight ||
                     (weight == best.Weight && order < bestOrder)));
            if (!isBetter)
                continue;

            best = new CrimeWeakSpot(skillId, score, weight, remaining);
            bestOrder = order;
        }

        return best;
    }

    public static double WeightShare(CrimeQueryResult crime, string skillId)
    {
        ArgumentNullException.ThrowIfNull(crime);
        if (string.IsNullOrWhiteSpace(skillId))
            return 0d;

        var total = crime.SuccessWeights.Values
            .Where(weight => double.IsFinite(weight) && weight > 0d)
            .Sum();
        if (!double.IsFinite(total) || total <= 0d)
            return 0d;
        if (!crime.SuccessWeights.TryGetValue(skillId, out var weight) ||
            !double.IsFinite(weight) ||
            weight <= 0d)
        {
            return 0d;
        }

        return weight / total;
    }

    internal static int SkillOrder(string skillId)
    {
        for (var index = 0; index < SkillIds.All.Count; index++)
        {
            if (string.Equals(SkillIds.All[index], skillId, StringComparison.Ordinal))
                return index;
        }
        return int.MaxValue;
    }
}
