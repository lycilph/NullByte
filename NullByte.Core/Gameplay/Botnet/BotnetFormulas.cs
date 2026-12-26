using NullByte.Core.Gameplay.Augmentations;

namespace NullByte.Core.Gameplay.Botnet;

/// <summary>Botnet production and cost rules.</summary>
internal static class BotnetFormulas
{
    public static double Production(BotnetNodeState node, BalanceConfig balance, AugmentationModifiers modifiers) =>
        node.Level
        * balance.BotnetProductionPerLevel
        * Math.Pow(balance.BotnetRamProductionBase, node.Ram - 1)
        * ((node.Cores + 5) / 6.0)
        * balance.BotnetProductionMultiplier
        * modifiers.Get(AugmentationModifier.BotnetProduction);

    /// <summary>Returns null when the cost does not fit the money range.</summary>
    public static decimal? NodeCost(int existingNodes, BalanceConfig balance, AugmentationModifiers modifiers) =>
        ToCost(balance.BotnetNodeBaseCost * Math.Pow(balance.BotnetNodeCostGrowth, existingNodes), balance, modifiers);

    /// <summary>Returns null when the upgrade is maxed or its cost does not fit the money range.</summary>
    public static decimal? UpgradeCost(
        BotnetNodeState node,
        BotnetUpgradeKind kind,
        BalanceConfig balance,
        AugmentationModifiers modifiers)
    {
        if (IsMaxed(node, kind, balance))
            return null;

        var cost = kind switch
        {
            BotnetUpgradeKind.Level =>
                balance.BotnetLevelBaseCost * Math.Pow(balance.BotnetLevelCostGrowth, node.Level - 1),
            BotnetUpgradeKind.Ram =>
                node.Ram * balance.BotnetRamBaseCost * Math.Pow(balance.BotnetRamCostGrowth, int.Log2(node.Ram)),
            BotnetUpgradeKind.Cores =>
                balance.BotnetCoreBaseCost * Math.Pow(balance.BotnetCoreCostGrowth, node.Cores - 1),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown botnet upgrade.")
        };
        return ToCost(cost, balance, modifiers);
    }

    public static bool IsMaxed(BotnetNodeState node, BotnetUpgradeKind kind, BalanceConfig balance) => kind switch
    {
        BotnetUpgradeKind.Level => node.Level >= balance.BotnetMaxLevel,
        // RAM doubles, so the next step must still fit under the cap.
        BotnetUpgradeKind.Ram => node.Ram > balance.BotnetMaxRam / 2,
        BotnetUpgradeKind.Cores => node.Cores >= balance.BotnetMaxCores,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown botnet upgrade.")
    };

    private static decimal? ToCost(double baseCost, BalanceConfig balance, AugmentationModifiers modifiers)
    {
        var cost = baseCost * balance.BotnetPurchaseCostMultiplier * modifiers.Get(AugmentationModifier.BotnetCost);
        // A BotnetCost factor below one is a discount.
        return double.IsFinite(cost) && cost >= 0d && cost < (double)decimal.MaxValue ? (decimal)cost : null;
    }
}
