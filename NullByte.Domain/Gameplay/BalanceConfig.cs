namespace NullByte.Domain.Gameplay;

/// <summary>Balance values used by player skills and server actions.</summary>
public sealed record BalanceConfig
{
    public double HackChanceSkillFactor { get; init; } = 1.75;
    public double HackingChanceMultiplier { get; init; } = 1.0;
    public double HackingIntelligenceBonus { get; init; } = 1.0;
    public double HackBalanceFactor { get; init; } = 240.0;
    public double HackingMoneyMultiplier { get; init; } = 1.0;
    public double HackSecurityIncrease { get; init; } = 0.002;
    public double GrowSecurityIncrease { get; init; } = 0.004;
    public double WeakenSecurityDecrease { get; init; } = 0.05;
    public double HackTimeMultiplier { get; init; } = 5.0;
    public double HackDifficultyFactor { get; init; } = 2.5;
    public double HackDifficultyBase { get; init; } = 500.0;
    public double HackSkillBase { get; init; } = 50.0;
    public double HackingSpeedMultiplier { get; init; } = 1.0;
    public double GrowDurationMultiplier { get; init; } = 3.2;
    public double WeakenDurationMultiplier { get; init; } = 4.0;
    public double BackdoorDurationMultiplier { get; init; } = 1.0;
    public double HackingSkillMultiplier { get; init; } = 1.0;
    public double StrengthSkillMultiplier { get; init; } = 1.0;
    public double DefenseSkillMultiplier { get; init; } = 1.0;
    public double DexteritySkillMultiplier { get; init; } = 1.0;
    public double AgilitySkillMultiplier { get; init; } = 1.0;
    public double CharismaSkillMultiplier { get; init; } = 1.0;
    public double SkillLogarithmMultiplier { get; init; } = 32.0;
    public double SkillExperienceOffset { get; init; } = 534.6;
    public double SkillLevelOffset { get; init; } = 200.0;
    public double BaseHackingExperience { get; init; } = 3.0;
    public double FailedHackExperienceFactor { get; init; } = 0.25;
    public double HackingExperienceDifficultyFactor { get; init; } = 0.3;
    public double HackingExperienceMultiplier { get; init; } = 1.0;
    public double ServerBaseGrowthIncrement { get; init; } = 0.03;
    public double ServerMaximumGrowthRate { get; init; } = 1.0035;
    public double ServerGrowthMultiplier { get; init; } = 1.0;

    // Botnet balance (legacy Version0_8 values).
    public double BotnetProductionMultiplier { get; init; } = 1.0;
    public double BotnetPurchaseCostMultiplier { get; init; } = 1.0;
    public double BotnetProductionPerLevel { get; init; } = 1.5;
    public double BotnetRamProductionBase { get; init; } = 1.035;
    public double BotnetNodeBaseCost { get; init; } = 1_000;
    public double BotnetNodeCostGrowth { get; init; } = 1.85;
    public double BotnetLevelBaseCost { get; init; } = 500;
    public double BotnetLevelCostGrowth { get; init; } = 1.04;
    public double BotnetRamBaseCost { get; init; } = 30_000;
    public double BotnetRamCostGrowth { get; init; } = 1.28;
    public double BotnetCoreBaseCost { get; init; } = 500_000;
    public double BotnetCoreCostGrowth { get; init; } = 1.48;
    public int BotnetMaxLevel { get; init; } = 200;
    public int BotnetMaxRam { get; init; } = 64;
    public int BotnetMaxCores { get; init; } = 16;
    // Cloud server balance (legacy Version0_8 values).
    public int CloudServerMaxCount { get; init; } = 5;
    public double CloudServerBaseCost { get; init; } = 100_000;
    public double CloudServerCostGrowth { get; init; } = 2.0;
    public double CloudServerRamUpgradeBaseCost { get; init; } = 50_000;
    public double CloudServerRamUpgradeCostGrowth { get; init; } = 2.0;
    public double UnfocusedRewardFactor { get; init; } = 0.8;
    public double CrimeFailureExperienceFactor { get; init; } = 0.25;
    public double CrimeSkillDivisor { get; init; } = 975.0;
    public double ClassCostMultiplier { get; init; } = 1.0;
    public double ClassExperienceMultiplier { get; init; } = 1.0;
    public double JobSalaryMultiplier { get; init; } = 1.0;
    public double JobExperienceMultiplier { get; init; } = 1.0;
    public double JobReputationMultiplier { get; init; } = 1.0;
    public double JobReputationSkillDivisor { get; init; } = 975.0;
    public double CrimeMoneyMultiplier { get; init; } = 1.0;
    public double CrimeExperienceMultiplier { get; init; } = 1.0;
    public double FactionWorkReputationPerSecond { get; init; } = 10.0;
    public double FactionReputationSkillDivisor { get; init; } = 975.0;
    public double FactionFieldWorkFactor { get; init; } = 0.9;
    public double FactionSecurityWorkFactor { get; init; } = 0.8;
    public double FactionWorkExperiencePerSecond { get; init; } = 1.0;
    public double FactionReputationMultiplier { get; init; } = 1.0;
    public double FavorReputationBonusPerPoint { get; init; } = 0.01;
    public double FavorReputationBase { get; init; } = 500.0;
    public double FavorReputationGrowth { get; init; } = 1.02;
    public double AugmentationPriceMultiplier { get; init; } = 1.0;
    public double AugmentationReputationMultiplier { get; init; } = 1.0;
    public double AugmentationQueuePriceGrowth { get; init; } = 1.9;
    public double RepeatableAugmentationCostGrowth { get; init; } = 1.14;
}
