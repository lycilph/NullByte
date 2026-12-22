using NullByte.Core.Gameplay;

namespace NullByte.Core.Tests.Infrastructure;

internal static class TestBalance
{
    public static BalanceConfig Default { get; } = new()
    {
        HackChanceSkillFactor = 1.75,
        HackingChanceMultiplier = 1.0,
        HackBalanceFactor = 240.0,
        HackingMoneyMultiplier = 1.0,
        HackSecurityIncrease = 0.002,
        HackTimeMultiplier = 1.0,
        HackDifficultyFactor = 2.5,
        HackDifficultyBase = 500.0,
        HackSkillBase = 50.0,
        SkillLogarithmMultiplier = 32.0,
        SkillExperienceOffset = 534.6,
        SkillLevelOffset = 200.0,
        BaseHackingExperience = 3.0,
        FailedHackExperienceFactor = 0.25,
        HackingExperienceDifficultyFactor = 0.3,
        HackingExperienceMultiplier = 1.0,
        UnfocusedRewardFactor = 0.8,
        ClassCostMultiplier = 1.0m,
        ClassExperienceMultiplier = 1.0,
        FactionWorkReputationPerSecond = 10.0,
        FactionReputationSkillDivisor = 975.0,
        FactionWorkExperiencePerSecond = 1.0,
        FactionReputationMultiplier = 1.0,
        FavorReputationBonusPerPoint = 0.01,
        FavorReputationBase = 500.0,
        FavorReputationGrowth = 1.02,
        AugmentationPriceMultiplier = 1.0,
        AugmentationReputationMultiplier = 1.0,
        AugmentationQueuePriceGrowth = 1.9,
        RepeatableAugmentationCostGrowth = 1.14,
        GrowSecurityIncrease = 0.004,
        WeakenSecurityDecrease = 0.05,
        GrowDurationMultiplier = 3.2,
        WeakenDurationMultiplier = 4.0,
        BackdoorDurationMultiplier = 1.0,
        AnalyzeDurationSeconds = 2.0,
        ServerBaseGrowthIncrement = 0.03,
        ServerMaximumGrowthRate = 1.0035,
        ServerGrowthMultiplier = 1.0
    };
}
