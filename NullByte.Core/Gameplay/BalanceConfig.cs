using NullByte.Core.Content;

namespace NullByte.Core.Gameplay;

/// <summary>Balance values for the implemented hacking, skill, activity and timing rules.</summary>
public sealed record BalanceConfig
{
    public required double HackChanceSkillFactor { get; init; }
    public required double HackingChanceMultiplier { get; init; }
    public required double HackingIntelligenceBonus { get; init; }
    public required double HackBalanceFactor { get; init; }
    public required double HackingMoneyMultiplier { get; init; }
    public required double HackSecurityIncrease { get; init; }
    public required double HackTimeMultiplier { get; init; }
    public required double HackDifficultyFactor { get; init; }
    public required double HackDifficultyBase { get; init; }
    public required double HackSkillBase { get; init; }
    public required double HackingSpeedMultiplier { get; init; }
    public required double HackingSkillMultiplier { get; init; }
    public required double StrengthSkillMultiplier { get; init; }
    public required double DefenseSkillMultiplier { get; init; }
    public required double DexteritySkillMultiplier { get; init; }
    public required double AgilitySkillMultiplier { get; init; }
    public required double CharismaSkillMultiplier { get; init; }
    public required double SkillLogarithmMultiplier { get; init; }
    public required double SkillExperienceOffset { get; init; }
    public required double SkillLevelOffset { get; init; }
    public required double BaseHackingExperience { get; init; }
    public required double FailedHackExperienceFactor { get; init; }
    public required double HackingExperienceDifficultyFactor { get; init; }
    public required double HackingExperienceMultiplier { get; init; }
    public required double UnfocusedRewardFactor { get; init; }
    public required double CrimeExperienceMultiplier { get; init; }
    public required double CrimeFailureExperienceFactor { get; init; }
    public required double CrimeSkillDivisor { get; init; }
    public required double CrimeMoneyMultiplier { get; init; }
    public required decimal ClassCostMultiplier { get; init; }
    public required double ClassExperienceMultiplier { get; init; }
    public required double JobSalaryMultiplier { get; init; }
    public required double JobExperienceMultiplier { get; init; }
    public required double JobReputationMultiplier { get; init; }
    public required double JobReputationSkillDivisor { get; init; }
    public required double FactionWorkReputationPerSecond { get; init; }
    public required double FactionReputationSkillDivisor { get; init; }
    public required double FactionFieldWorkFactor { get; init; }
    public required double FactionSecurityWorkFactor { get; init; }
    public required double FactionWorkExperiencePerSecond { get; init; }
    public required double FactionReputationMultiplier { get; init; }
    public required double FavorReputationBonusPerPoint { get; init; }
    public required double FavorReputationBase { get; init; }
    public required double FavorReputationGrowth { get; init; }
    public required double AugmentationPriceMultiplier { get; init; }
    public required double AugmentationReputationMultiplier { get; init; }
    public required double AugmentationQueuePriceGrowth { get; init; }
    public required double RepeatableAugmentationCostGrowth { get; init; }
    public required double GrowSecurityIncrease { get; init; }
    public required double WeakenSecurityDecrease { get; init; }
    public required double GrowDurationMultiplier { get; init; }
    public required double WeakenDurationMultiplier { get; init; }
    public required double BackdoorDurationMultiplier { get; init; }
    public required double AnalyzeDurationSeconds { get; init; }
    public required double ServerBaseGrowthIncrement { get; init; }
    public required double ServerMaximumGrowthRate { get; init; }
    public required double ServerGrowthMultiplier { get; init; }
    public required double BotnetProductionMultiplier { get; init; }
    public required double BotnetPurchaseCostMultiplier { get; init; }
    public required double BotnetProductionPerLevel { get; init; }
    public required double BotnetRamProductionBase { get; init; }
    public required double BotnetNodeBaseCost { get; init; }
    public required double BotnetNodeCostGrowth { get; init; }
    public required double BotnetLevelBaseCost { get; init; }
    public required double BotnetLevelCostGrowth { get; init; }
    public required double BotnetRamBaseCost { get; init; }
    public required double BotnetRamCostGrowth { get; init; }
    public required double BotnetCoreBaseCost { get; init; }
    public required double BotnetCoreCostGrowth { get; init; }
    public required int BotnetMaxLevel { get; init; }
    public required int BotnetMaxRam { get; init; }
    public required int BotnetMaxCores { get; init; }
    public required int CloudServerMaxCount { get; init; }
    public required double CloudServerBaseCost { get; init; }
    public required double CloudServerCostGrowth { get; init; }
    public required double CloudServerRamUpgradeBaseCost { get; init; }
    public required double CloudServerRamUpgradeCostGrowth { get; init; }
    public required decimal StartingMoney { get; init; }

    public void Validate() => ContentValidation.ThrowFirst(ValidateDiagnostics());

    public IReadOnlyList<ContentValidationDiagnostic> ValidateDiagnostics() =>
        ContentValidation.Validate(this);
}