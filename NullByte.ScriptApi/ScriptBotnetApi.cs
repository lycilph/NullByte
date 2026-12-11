namespace NullByte.ScriptApi;

/// <summary>Botnet management exposed through <c>nb.Botnet</c>.</summary>
public interface IScriptBotnetApi
{
    /// <summary>Gets the number of botnet nodes currently owned.</summary>
    [RamCost(0.5)]
    Task<int> NumberOfNodesAsync();

    /// <summary>Purchases a new botnet node. Failure (for example insufficient funds) is reported in the result, not thrown.</summary>
    [RamCost(0.5)]
    Task<ScriptBotnetPurchaseResult> PurchaseNodeAsync();

    /// <summary>Gets the stats (level, RAM, cores and production) of a botnet node. Throws <see cref="ScriptApiException"/> (<c>index-out-of-range</c>) for a missing node.</summary>
    [RamCost(0.5)]
    Task<ScriptBotnetNodeInfo> GetNodeStatsAsync(int nodeIndex);

    /// <summary>Gets the cost of the next botnet node, or null if it is out of range.</summary>
    [RamCost(0.5)]
    Task<decimal?> GetNextNodeCostAsync();

    /// <summary>Gets the cost of upgrading a node's level, or null if there is no such node or upgrade.</summary>
    [RamCost(0.5)]
    Task<decimal?> GetLevelUpgradeCostAsync(int nodeIndex);

    /// <summary>Gets the cost of upgrading a node's RAM, or null if there is no such node or upgrade.</summary>
    [RamCost(0.5)]
    Task<decimal?> GetRamUpgradeCostAsync(int nodeIndex);

    /// <summary>Gets the cost of adding a core to a node, or null if there is no such node or upgrade.</summary>
    [RamCost(0.5)]
    Task<decimal?> GetCoreUpgradeCostAsync(int nodeIndex);

    /// <summary>Upgrades a node's level.</summary>
    [RamCost(0.5)]
    Task<ScriptBotnetPurchaseResult> UpgradeLevelAsync(int nodeIndex);

    /// <summary>Doubles a node's RAM.</summary>
    [RamCost(0.5)]
    Task<ScriptBotnetPurchaseResult> UpgradeRamAsync(int nodeIndex);

    /// <summary>Adds one core to a node.</summary>
    [RamCost(0.5)]
    Task<ScriptBotnetPurchaseResult> UpgradeCoreAsync(int nodeIndex);
}

/// <summary>Stats of one botnet node.</summary>
public sealed record ScriptBotnetNodeInfo(int Level, int Ram, int Cores, double ProductionPerSecond);

/// <summary>Outcome of a botnet purchase or upgrade. Code is the stable rejection code when Succeeded is false.</summary>
public sealed record ScriptBotnetPurchaseResult(
    bool Succeeded,
    string? FailureMessage,
    decimal Cost,
    int NodeIndex,
    string Code = "");
