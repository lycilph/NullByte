namespace NullByte.Content.Balance;

/// <summary>Validates the required values and numeric safety of authored balance content.</summary>
public sealed class BalanceConfigContentValidator
{
    private static readonly HashSet<string> RequiredValues = new(StringComparer.OrdinalIgnoreCase)
    {
        "hackChanceSkillFactor",
        "hackingChanceMultiplier",
        "hackingIntelligenceBonus",
        "hackBalanceFactor",
        "hackingMoneyMultiplier",
        "hackSecurityIncrease",
        "growSecurityIncrease",
        "weakenSecurityDecrease",
        "hackTimeMultiplier",
        "hackDifficultyFactor",
        "hackDifficultyBase",
        "hackSkillBase",
        "hackingSpeedMultiplier",
        "growDurationMultiplier",
        "weakenDurationMultiplier",
        "backdoorDurationMultiplier",
        "hackingSkillMultiplier",
        "strengthSkillMultiplier",
        "defenseSkillMultiplier",
        "dexteritySkillMultiplier",
        "agilitySkillMultiplier",
        "charismaSkillMultiplier",
        "skillLogarithmMultiplier",
        "skillExperienceOffset",
        "skillLevelOffset",
        "baseHackingExperience",
        "failedHackExperienceFactor",
        "hackingExperienceDifficultyFactor",
        "hackingExperienceMultiplier",
        "serverBaseGrowthIncrement",
        "serverMaximumGrowthRate",
        "serverGrowthMultiplier",
        "botnetProductionMultiplier",
        "botnetPurchaseCostMultiplier",
        "botnetProductionPerLevel",
        "botnetRamProductionBase",
        "botnetNodeBaseCost",
        "botnetNodeCostGrowth",
        "botnetLevelBaseCost",
        "botnetLevelCostGrowth",
        "botnetRamBaseCost",
        "botnetRamCostGrowth",
        "botnetCoreBaseCost",
        "botnetCoreCostGrowth",
        "botnetMaxLevel",
        "botnetMaxRam",
        "botnetMaxCores",
        "cloudServerMaxCount",
        "cloudServerBaseCost",
        "cloudServerCostGrowth",
        "cloudServerRamUpgradeBaseCost",
        "cloudServerRamUpgradeCostGrowth",
        "unfocusedRewardFactor",
        "crimeFailureExperienceFactor",
        "crimeSkillDivisor",
        "classCostMultiplier",
        "classExperienceMultiplier",
        "jobSalaryMultiplier",
        "jobExperienceMultiplier",
        "jobReputationMultiplier",
        "jobReputationSkillDivisor",
        "crimeMoneyMultiplier",
        "crimeExperienceMultiplier",
        "factionWorkReputationPerSecond",
        "factionReputationSkillDivisor",
        "factionFieldWorkFactor",
        "factionSecurityWorkFactor",
        "factionWorkExperiencePerSecond",
        "factionReputationMultiplier",
        "favorReputationBonusPerPoint",
        "favorReputationBase",
        "favorReputationGrowth",
        "augmentationPriceMultiplier",
        "augmentationReputationMultiplier",
        "augmentationQueuePriceGrowth",
        "repeatableAugmentationCostGrowth",
    };

    public IReadOnlyList<BalanceContentValidationError> Validate(BalanceConfigContentDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        List<BalanceContentValidationError> errors = [];

        foreach (var name in RequiredValues)
        {
            if (!definition.ContainsKey(name))
                errors.Add(new BalanceContentValidationError("balance.value.required", name, "Required balance value is missing."));
        }

        foreach (var (name, value) in definition)
        {
            if (string.IsNullOrWhiteSpace(name))
                errors.Add(new BalanceContentValidationError("balance.value.name.required", "balance", "Balance value names must not be empty."));
            else if (!RequiredValues.Contains(name))
                errors.Add(new BalanceContentValidationError("balance.value.unknown", name, "Unknown balance value."));
            if (!double.IsFinite(value) || value < 0)
                errors.Add(new BalanceContentValidationError("value.nonNegative", name, "Balance values must be finite and non-negative."));
        }

        return errors;
    }
}
