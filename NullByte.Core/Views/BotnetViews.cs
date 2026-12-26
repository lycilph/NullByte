using System.Collections.Immutable;

namespace NullByte.Core.Views;

/// <summary>Small botnet summary published with every view; details are read with GetBotnetQuery.</summary>
public sealed record BotnetView(int NodeCount, int UpgradeCount, double ProductionPerSecond, decimal TotalEarned);

public sealed record BotnetDetailsView(
    double ProductionPerSecond,
    decimal TotalEarned,
    decimal? NextNodeCost,
    ImmutableArray<BotnetNodeView> Nodes);

/// <summary>A null cost means the upgrade is maxed.</summary>
public sealed record BotnetNodeView(
    int Index,
    int Level,
    int Ram,
    int Cores,
    double ProductionPerSecond,
    decimal? LevelUpgradeCost,
    decimal? RamUpgradeCost,
    decimal? CoresUpgradeCost);
