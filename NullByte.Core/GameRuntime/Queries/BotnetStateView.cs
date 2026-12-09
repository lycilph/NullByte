using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

/// <summary>Botnet values refreshed on activation and after botnet commands.</summary>
public sealed record BotnetStateView(
    int NodeCount,
    double ProductionPerSecond,
    decimal NextNodeCost,
    ImmutableArray<BotnetNodeView> Nodes);

/// <summary>One botnet node's state and available upgrade costs.</summary>
public sealed record BotnetNodeView(
    int Index,
    int Level,
    int Ram,
    int Cores,
    double ProductionPerSecond,
    decimal? LevelUpgradeCost,
    decimal? RamUpgradeCost,
    decimal? CoresUpgradeCost);