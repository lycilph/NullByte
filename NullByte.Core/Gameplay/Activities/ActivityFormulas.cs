using NullByte.Core.Content;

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

    public static decimal CalculateStudyCost(
        decimal costPerSecond,
        decimal facilityCostMultiplier,
        TimeSpan elapsed,
        BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (costPerSecond < 0m)
            throw new ArgumentOutOfRangeException(nameof(costPerSecond));
        if (facilityCostMultiplier <= 0m)
            throw new ArgumentOutOfRangeException(nameof(facilityCostMultiplier));
        if (elapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        if (balance.ClassCostMultiplier < 0m)
            throw new InvalidOperationException("The class cost multiplier must be non-negative.");

        var seconds = elapsed.Ticks / (decimal)TimeSpan.TicksPerSecond;
        return costPerSecond * facilityCostMultiplier * balance.ClassCostMultiplier * seconds;
    }

    public static double CalculateStudyExperiencePerSecond(
        StudyCourseDefinition course,
        StudyFacilityDefinition facility,
        ActivityMode mode,
        BalanceConfig balance,
        double experienceMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(course);
        ArgumentNullException.ThrowIfNull(facility);
        ArgumentNullException.ThrowIfNull(balance);
        if (!double.IsFinite(course.HackingExperiencePerSecond) || course.HackingExperiencePerSecond < 0d)
            throw new ArgumentOutOfRangeException(nameof(course));
        if (!double.IsFinite(facility.ExperienceMultiplier) || facility.ExperienceMultiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(facility));
        if (!double.IsFinite(balance.ClassExperienceMultiplier) || balance.ClassExperienceMultiplier < 0d)
            throw new InvalidOperationException("The class experience multiplier must be finite and non-negative.");
        if (!double.IsFinite(experienceMultiplier) || experienceMultiplier < 0d)
            throw new ArgumentOutOfRangeException(nameof(experienceMultiplier), "Experience multiplier must be finite and non-negative.");

        var facilityFactor = course.CostPerSecond > 0m ? facility.ExperienceMultiplier : 1d;
        return course.HackingExperiencePerSecond *
               facilityFactor *
               balance.ClassExperienceMultiplier *
               RewardFactor(mode, balance) *
               experienceMultiplier;
    }
}
