using NullByte.Domain.Botnet;
using BotnetState = NullByte.Domain.Botnet.Botnet;

namespace NullByte.Domain.Gameplay;

/// <summary>Calculates legacy-compatible botnet production and purchase costs.</summary>
public sealed class BotnetFormulas
{
    private readonly BalanceConfig balance;

    public BotnetFormulas(BalanceConfig balance)
    {
        this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
    }

    public double CalculateNodeProduction(BotnetNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return CalculateProduction(node.Level, node.Ram, node.Cores);
    }

    public double CalculateProduction(int level, int ram, int cores)
    {
        if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
        if (ram < 1) throw new ArgumentOutOfRangeException(nameof(ram));
        if (cores < 1) throw new ArgumentOutOfRangeException(nameof(cores));

        return level
            * balance.BotnetProductionPerLevel
            * Math.Pow(balance.BotnetRamProductionBase, ram - 1)
            * ((cores + 5) / 6.0)
            * balance.BotnetProductionMultiplier;
    }

    public double CalculateTotalProduction(BotnetState botnet)
    {
        ArgumentNullException.ThrowIfNull(botnet);
        return botnet.Nodes.Sum(CalculateNodeProduction);
    }

    public double CalculateNodePurchaseCost(int existingNodeCount)
    {
        if (existingNodeCount < 0) throw new ArgumentOutOfRangeException(nameof(existingNodeCount));
        return balance.BotnetNodeBaseCost * Math.Pow(balance.BotnetNodeCostGrowth, existingNodeCount)
            * balance.BotnetPurchaseCostMultiplier;
    }

    public double CalculateLevelUpgradeCost(int currentLevel)
    {
        if (currentLevel < 1) throw new ArgumentOutOfRangeException(nameof(currentLevel));
        return balance.BotnetLevelBaseCost * Math.Pow(balance.BotnetLevelCostGrowth, currentLevel - 1)
            * balance.BotnetPurchaseCostMultiplier;
    }

    public double CalculateRamUpgradeCost(int currentRam)
    {
        if (currentRam < 1 || !int.IsPow2(currentRam)) throw new ArgumentOutOfRangeException(nameof(currentRam));
        return currentRam * balance.BotnetRamBaseCost * Math.Pow(balance.BotnetRamCostGrowth, int.Log2(currentRam))
            * balance.BotnetPurchaseCostMultiplier;
    }

    public double CalculateCoreUpgradeCost(int currentCores)
    {
        if (currentCores < 1) throw new ArgumentOutOfRangeException(nameof(currentCores));
        return balance.BotnetCoreBaseCost * Math.Pow(balance.BotnetCoreCostGrowth, currentCores - 1)
            * balance.BotnetPurchaseCostMultiplier;
    }

    public double? CalculateUpgradeCost(BotnetNode node, BotnetUpgradeKind kind)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (IsMaxed(node, kind)) return null;

        return kind switch
        {
            BotnetUpgradeKind.Level => CalculateLevelUpgradeCost(node.Level),
            BotnetUpgradeKind.Ram => CalculateRamUpgradeCost(node.Ram),
            BotnetUpgradeKind.Cores => CalculateCoreUpgradeCost(node.Cores),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown botnet upgrade.")
        };
    }

    public bool IsMaxed(BotnetNode node, BotnetUpgradeKind kind)
    {
        ArgumentNullException.ThrowIfNull(node);
        return kind switch
        {
            BotnetUpgradeKind.Level => node.Level >= balance.BotnetMaxLevel,
            BotnetUpgradeKind.Ram => node.Ram >= balance.BotnetMaxRam,
            BotnetUpgradeKind.Cores => node.Cores >= balance.BotnetMaxCores,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown botnet upgrade.")
        };
    }
}
