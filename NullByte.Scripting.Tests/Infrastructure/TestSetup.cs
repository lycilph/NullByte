using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Scripting.Tests.Infrastructure;

internal static class TestSetup
{
    public static readonly ServerId HomeId = new(Guid.Parse("11111111-1111-1111-1111-111111111111"));
    public static readonly ServerId N00dlesId = new(Guid.Parse("22222222-2222-2222-2222-222222222222"));
    public static readonly ServerId MissingId = new(Guid.Parse("99999999-9999-9999-9999-999999999999"));

    public static GameSetup Starter { get; } = new()
    {
        Servers =
        [
            new ServerDefinition(HomeId, "home", 0m, 0m, 1d, 1d, 0d, 1, 0d, 8d, StartingRootAccess: true),
            new ServerDefinition(N00dlesId, "n00dles", 25_000m, 50_000m, 2d, 3d, 3d, 1, 28d, 4d, StartingRootAccess: true)
        ],
        Connections =
        [
            new NetworkLink(HomeId, N00dlesId)
        ],
        HomeServerId = HomeId,
        Balance = new BalanceConfig
        {
            HackChanceSkillFactor = 1.75,
            HackingChanceMultiplier = 1.0,
            HackingIntelligenceBonus = 1.0,
            HackBalanceFactor = 240.0,
            HackingMoneyMultiplier = 1.0,
            HackSecurityIncrease = 0.002,
            HackTimeMultiplier = 1.0,
            HackDifficultyFactor = 2.5,
            HackDifficultyBase = 500.0,
            HackSkillBase = 50.0,
            HackingSpeedMultiplier = 1.0,
            HackingSkillMultiplier = 1.0,
            StrengthSkillMultiplier = 1.0,
            DefenseSkillMultiplier = 1.0,
            DexteritySkillMultiplier = 1.0,
            AgilitySkillMultiplier = 1.0,
            CharismaSkillMultiplier = 1.0,
            SkillLogarithmMultiplier = 32.0,
            SkillExperienceOffset = 534.6,
            SkillLevelOffset = 200.0,
            BaseHackingExperience = 3.0,
            FailedHackExperienceFactor = 0.25,
            HackingExperienceDifficultyFactor = 0.3,
            HackingExperienceMultiplier = 1.0,
            UnfocusedRewardFactor = 0.8,
            CrimeExperienceMultiplier = 1.0,
            CrimeFailureExperienceFactor = 0.25,
            CrimeSkillDivisor = 975.0,
            CrimeMoneyMultiplier = 1.0,
            ClassCostMultiplier = 1.0m,
            ClassExperienceMultiplier = 1.0,
            JobSalaryMultiplier = 1.0,
            JobExperienceMultiplier = 1.0,
            JobReputationMultiplier = 1.0,
            JobReputationSkillDivisor = 975.0,
            FactionWorkReputationPerSecond = 10.0,
            FactionReputationSkillDivisor = 975.0,
            FactionFieldWorkFactor = 0.9,
            FactionSecurityWorkFactor = 0.8,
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
            ServerGrowthMultiplier = 1.0,
            BotnetProductionMultiplier = 1.0,
            BotnetPurchaseCostMultiplier = 1.0,
            BotnetProductionPerLevel = 1.5,
            BotnetRamProductionBase = 1.035,
            BotnetNodeBaseCost = 1000.0,
            BotnetNodeCostGrowth = 1.85,
            BotnetLevelBaseCost = 500.0,
            BotnetLevelCostGrowth = 1.04,
            BotnetRamBaseCost = 30000.0,
            BotnetRamCostGrowth = 1.28,
            BotnetCoreBaseCost = 500000.0,
            BotnetCoreCostGrowth = 1.48,
            BotnetMaxLevel = 200,
            BotnetMaxRam = 64,
            BotnetMaxCores = 16,
            CloudServerMaxCount = 5,
            CloudServerBaseCost = 100_000.0,
            CloudServerCostGrowth = 2.0,
            CloudServerRamUpgradeBaseCost = 50_000.0,
            CloudServerRamUpgradeCostGrowth = 2.0,
            StartingMoney = 0m
        },
        Content = TestContent.Starter
    };
}
