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

    public void Validate()
    {
        ValidateNonNegative(nameof(HackChanceSkillFactor), HackChanceSkillFactor);
        ValidateNonNegative(nameof(HackingChanceMultiplier), HackingChanceMultiplier);
        ValidatePositive(nameof(HackingIntelligenceBonus), HackingIntelligenceBonus);
        ValidatePositive(nameof(HackBalanceFactor), HackBalanceFactor);
        ValidateNonNegative(nameof(HackingMoneyMultiplier), HackingMoneyMultiplier);
        ValidateNonNegative(nameof(HackSecurityIncrease), HackSecurityIncrease);
        ValidatePositive(nameof(HackTimeMultiplier), HackTimeMultiplier);
        ValidateNonNegative(nameof(HackDifficultyFactor), HackDifficultyFactor);
        ValidateNonNegative(nameof(HackDifficultyBase), HackDifficultyBase);
        ValidateNonNegative(nameof(HackSkillBase), HackSkillBase);
        ValidatePositive(nameof(HackingSpeedMultiplier), HackingSpeedMultiplier);
        ValidatePositive(nameof(HackingSkillMultiplier), HackingSkillMultiplier);
        ValidatePositive(nameof(StrengthSkillMultiplier), StrengthSkillMultiplier);
        ValidatePositive(nameof(DefenseSkillMultiplier), DefenseSkillMultiplier);
        ValidatePositive(nameof(DexteritySkillMultiplier), DexteritySkillMultiplier);
        ValidatePositive(nameof(AgilitySkillMultiplier), AgilitySkillMultiplier);
        ValidatePositive(nameof(CharismaSkillMultiplier), CharismaSkillMultiplier);
        ValidatePositive(nameof(SkillLogarithmMultiplier), SkillLogarithmMultiplier);
        ValidateNonNegative(nameof(SkillExperienceOffset), SkillExperienceOffset);
        ValidateNonNegative(nameof(SkillLevelOffset), SkillLevelOffset);
        ValidateNonNegative(nameof(BaseHackingExperience), BaseHackingExperience);
        ValidateNonNegative(nameof(FailedHackExperienceFactor), FailedHackExperienceFactor);
        ValidateNonNegative(nameof(HackingExperienceDifficultyFactor), HackingExperienceDifficultyFactor);
        ValidateNonNegative(nameof(HackingExperienceMultiplier), HackingExperienceMultiplier);
        ValidateNonNegative(nameof(UnfocusedRewardFactor), UnfocusedRewardFactor);
        if (UnfocusedRewardFactor > 1d)
            throw new ArgumentOutOfRangeException(nameof(UnfocusedRewardFactor), "Unfocused reward factor cannot exceed one.");
        ValidateNonNegative(nameof(CrimeExperienceMultiplier), CrimeExperienceMultiplier);
        ValidateNonNegative(nameof(CrimeFailureExperienceFactor), CrimeFailureExperienceFactor);
        ValidatePositive(nameof(CrimeSkillDivisor), CrimeSkillDivisor);
        ValidateNonNegative(nameof(CrimeMoneyMultiplier), CrimeMoneyMultiplier);
        if (ClassCostMultiplier < 0m)
            throw new ArgumentOutOfRangeException(nameof(ClassCostMultiplier), "Class cost multiplier must be non-negative.");
        ValidateNonNegative(nameof(ClassExperienceMultiplier), ClassExperienceMultiplier);
        ValidateNonNegative(nameof(JobSalaryMultiplier), JobSalaryMultiplier);
        ValidateNonNegative(nameof(JobExperienceMultiplier), JobExperienceMultiplier);
        ValidateNonNegative(nameof(JobReputationMultiplier), JobReputationMultiplier);
        ValidatePositive(nameof(JobReputationSkillDivisor), JobReputationSkillDivisor);
        ValidateNonNegative(nameof(FactionWorkReputationPerSecond), FactionWorkReputationPerSecond);
        ValidatePositive(nameof(FactionReputationSkillDivisor), FactionReputationSkillDivisor);
        ValidateNonNegative(nameof(FactionFieldWorkFactor), FactionFieldWorkFactor);
        ValidateNonNegative(nameof(FactionSecurityWorkFactor), FactionSecurityWorkFactor);
        ValidateNonNegative(nameof(FactionWorkExperiencePerSecond), FactionWorkExperiencePerSecond);
        ValidateNonNegative(nameof(FactionReputationMultiplier), FactionReputationMultiplier);
        ValidateNonNegative(nameof(FavorReputationBonusPerPoint), FavorReputationBonusPerPoint);
        ValidatePositive(nameof(FavorReputationBase), FavorReputationBase);
        ValidateAtLeastOne(nameof(FavorReputationGrowth), FavorReputationGrowth);
        ValidateNonNegative(nameof(AugmentationPriceMultiplier), AugmentationPriceMultiplier);
        ValidateNonNegative(nameof(AugmentationReputationMultiplier), AugmentationReputationMultiplier);
        ValidateAtLeastOne(nameof(AugmentationQueuePriceGrowth), AugmentationQueuePriceGrowth);
        ValidateAtLeastOne(nameof(RepeatableAugmentationCostGrowth), RepeatableAugmentationCostGrowth);
        ValidateNonNegative(nameof(GrowSecurityIncrease), GrowSecurityIncrease);
        ValidateNonNegative(nameof(WeakenSecurityDecrease), WeakenSecurityDecrease);
        ValidatePositive(nameof(GrowDurationMultiplier), GrowDurationMultiplier);
        ValidatePositive(nameof(WeakenDurationMultiplier), WeakenDurationMultiplier);
        ValidatePositive(nameof(BackdoorDurationMultiplier), BackdoorDurationMultiplier);
        ValidatePositive(nameof(AnalyzeDurationSeconds), AnalyzeDurationSeconds);
        if (AnalyzeDurationSeconds > TimeSpan.MaxValue.TotalSeconds)
            throw new ArgumentOutOfRangeException(nameof(AnalyzeDurationSeconds), "Analyze duration must fit in a TimeSpan.");
        ValidateNonNegative(nameof(ServerBaseGrowthIncrement), ServerBaseGrowthIncrement);
        ValidateAtLeastOne(nameof(ServerMaximumGrowthRate), ServerMaximumGrowthRate);
        ValidatePositive(nameof(ServerGrowthMultiplier), ServerGrowthMultiplier);
        ValidateNonNegative(nameof(BotnetProductionMultiplier), BotnetProductionMultiplier);
        ValidateNonNegative(nameof(BotnetPurchaseCostMultiplier), BotnetPurchaseCostMultiplier);
        ValidateNonNegative(nameof(BotnetProductionPerLevel), BotnetProductionPerLevel);
        ValidateAtLeastOne(nameof(BotnetRamProductionBase), BotnetRamProductionBase);
        ValidateNonNegative(nameof(BotnetNodeBaseCost), BotnetNodeBaseCost);
        ValidateAtLeastOne(nameof(BotnetNodeCostGrowth), BotnetNodeCostGrowth);
        ValidateNonNegative(nameof(BotnetLevelBaseCost), BotnetLevelBaseCost);
        ValidateAtLeastOne(nameof(BotnetLevelCostGrowth), BotnetLevelCostGrowth);
        ValidateNonNegative(nameof(BotnetRamBaseCost), BotnetRamBaseCost);
        ValidateAtLeastOne(nameof(BotnetRamCostGrowth), BotnetRamCostGrowth);
        ValidateNonNegative(nameof(BotnetCoreBaseCost), BotnetCoreBaseCost);
        ValidateAtLeastOne(nameof(BotnetCoreCostGrowth), BotnetCoreCostGrowth);
        if (BotnetMaxLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(BotnetMaxLevel), "BotnetMaxLevel must be at least one.");
        if (BotnetMaxRam < 1)
            throw new ArgumentOutOfRangeException(nameof(BotnetMaxRam), "BotnetMaxRam must be at least one.");
        if (BotnetMaxCores < 1)
            throw new ArgumentOutOfRangeException(nameof(BotnetMaxCores), "BotnetMaxCores must be at least one.");
        if (CloudServerMaxCount < 0)
            throw new ArgumentOutOfRangeException(nameof(CloudServerMaxCount), "CloudServerMaxCount must be non-negative.");
        ValidateNonNegative(nameof(CloudServerBaseCost), CloudServerBaseCost);
        ValidateAtLeastOne(nameof(CloudServerCostGrowth), CloudServerCostGrowth);
        ValidateNonNegative(nameof(CloudServerRamUpgradeBaseCost), CloudServerRamUpgradeBaseCost);
        ValidateAtLeastOne(nameof(CloudServerRamUpgradeCostGrowth), CloudServerRamUpgradeCostGrowth);
        if (StartingMoney < 0m)
            throw new ArgumentOutOfRangeException(nameof(StartingMoney), "Starting money must be non-negative.");
    }

    private static void ValidateNonNegative(string name, double value)
    {
        if (!double.IsFinite(value) || value < 0d)
            throw new ArgumentOutOfRangeException(name, $"{name} must be finite and non-negative.");
    }

    private static void ValidatePositive(string name, double value)
    {
        if (!double.IsFinite(value) || value <= 0d)
            throw new ArgumentOutOfRangeException(name, $"{name} must be finite and positive.");
    }

    private static void ValidateAtLeastOne(string name, double value)
    {
        if (!double.IsFinite(value) || value < 1d)
            throw new ArgumentOutOfRangeException(name, $"{name} must be finite and at least one.");
    }
}
