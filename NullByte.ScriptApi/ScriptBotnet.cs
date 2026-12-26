namespace NullByte.ScriptApi;

public sealed record ScriptBotnetInfo(
    double ProductionPerSecond,
    decimal TotalEarned,
    decimal? NextNodeCost,
    IReadOnlyList<ScriptBotnetNode> Nodes);

/// <summary>A null cost means the upgrade is maxed.</summary>
public sealed record ScriptBotnetNode(
    int Index,
    int Level,
    int Ram,
    int Cores,
    double ProductionPerSecond,
    decimal? LevelUpgradeCost,
    decimal? RamUpgradeCost,
    decimal? CoresUpgradeCost);

public sealed record ScriptBotnetPurchase(int NodeIndex, decimal Cost);
