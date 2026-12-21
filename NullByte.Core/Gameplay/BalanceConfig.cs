namespace NullByte.Core.Gameplay;

/// <summary>Balance values for the implemented hacking, skill and timing rules.</summary>
public sealed record BalanceConfig
{
    public static BalanceConfig Default { get; } = new();

    public double HackChanceSkillFactor { get; init; } = 1.75;
    public double HackingChanceMultiplier { get; init; } = 1.0;
    public double HackBalanceFactor { get; init; } = 240.0;
    public double HackingMoneyMultiplier { get; init; } = 1.0;
    public double HackSecurityIncrease { get; init; } = 0.002;
    public double HackTimeMultiplier { get; init; } = 1.0;
    public double HackDifficultyFactor { get; init; } = 2.5;
    public double HackDifficultyBase { get; init; } = 500.0;
    public double HackSkillBase { get; init; } = 50.0;
    public double SkillLogarithmMultiplier { get; init; } = 32.0;
    public double SkillExperienceOffset { get; init; } = 534.6;
    public double SkillLevelOffset { get; init; } = 200.0;
    public double BaseHackingExperience { get; init; } = 3.0;
    public double FailedHackExperienceFactor { get; init; } = 0.25;
    public double HackingExperienceDifficultyFactor { get; init; } = 0.3;
    public double HackingExperienceMultiplier { get; init; } = 1.0;
    public double UnfocusedRewardFactor { get; init; } = 0.8;
    public decimal ClassCostMultiplier { get; init; } = 1.0m;
    public double ClassExperienceMultiplier { get; init; } = 1.0;
    public double FactionWorkReputationPerSecond { get; init; } = 10.0;
    public double FactionReputationSkillDivisor { get; init; } = 975.0;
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
