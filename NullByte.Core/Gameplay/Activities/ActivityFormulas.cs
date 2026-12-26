using NullByte.Core.Content;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

internal static class ActivityFormulas
{
    public static double RewardFactor(ActivityMode mode, BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);

        return mode switch
        {
            ActivityMode.Focused => 1d,
            ActivityMode.Background when double.IsFinite(balance.UnfocusedRewardFactor) &&
                                        balance.UnfocusedRewardFactor is >= 0d and <= 1d =>
                balance.UnfocusedRewardFactor,
            ActivityMode.Background => throw new InvalidOperationException(
                "The background reward factor must be finite and between zero and one."),
            _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown activity mode.")
        };
    }

    public static decimal CalculateCourseCost(
        CourseDefinition course,
        FacilityDefinition facility,
        TimeSpan elapsed,
        BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(course);
        ArgumentNullException.ThrowIfNull(facility);
        ArgumentNullException.ThrowIfNull(balance);
        if (course.CostPerSecond < 0m)
            throw new ArgumentOutOfRangeException(nameof(course));
        if (facility.CostMultiplier <= 0m)
            throw new ArgumentOutOfRangeException(nameof(facility));
        if (elapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        if (balance.ClassCostMultiplier < 0m)
            throw new InvalidOperationException("The class cost multiplier must be non-negative.");

        var seconds = elapsed.Ticks / (decimal)TimeSpan.TicksPerSecond;
        return course.CostPerSecond * facility.CostMultiplier * balance.ClassCostMultiplier * seconds;
    }

    public static ImmutableDictionary<string, double> CalculateCourseExperiencePerSecond(
        CourseDefinition course,
        FacilityDefinition facility,
        ActivityMode mode,
        BalanceConfig balance,
        AugmentationModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(course);
        ArgumentNullException.ThrowIfNull(facility);
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentNullException.ThrowIfNull(modifiers);
        if (!double.IsFinite(facility.ExperienceMultiplier) || facility.ExperienceMultiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(facility));
        if (!double.IsFinite(balance.ClassExperienceMultiplier) || balance.ClassExperienceMultiplier < 0d)
            throw new InvalidOperationException("The class experience multiplier must be finite and non-negative.");

        var facilityFactor = course.CostPerSecond > 0m ? facility.ExperienceMultiplier : 1d;
        var rewardFactor = RewardFactor(mode, balance);
        var result = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.Ordinal);
        foreach (var (skillId, rate) in course.ExperiencePerSecond)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"Unknown skill '{skillId}'.", nameof(course));
            if (!double.IsFinite(rate) || rate < 0d)
                throw new ArgumentOutOfRangeException(nameof(course), "Course experience rates must be finite and non-negative.");
            result[skillId] = rate *
                facilityFactor *
                balance.ClassExperienceMultiplier *
                rewardFactor *
                SkillFormulas.GetExperienceMultiplier(skillId, modifiers);
        }
        return result.ToImmutable();
    }

    public static ImmutableDictionary<string, double> CalculateRewardExperience(
        ImmutableDictionary<string, double> baseExperience,
        double rewardFactor,
        AugmentationModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(baseExperience);
        ArgumentNullException.ThrowIfNull(modifiers);
        if (!double.IsFinite(rewardFactor) || rewardFactor < 0d)
            throw new ArgumentOutOfRangeException(nameof(rewardFactor));

        var result = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.Ordinal);
        foreach (var (skillId, rate) in baseExperience)
            result[skillId] = rate * rewardFactor * SkillFormulas.GetExperienceMultiplier(skillId, modifiers);
        return result.ToImmutable();
    }
}
