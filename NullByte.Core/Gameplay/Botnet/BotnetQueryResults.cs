using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Botnet;

public sealed record BotnetDetailsQueryResult(
    double ProductionPerSecond,
    decimal TotalEarned,
    decimal? NextNodeCost,
    ImmutableArray<BotnetNodeQueryResult> Nodes);

/// <summary>A null cost means the upgrade is maxed.</summary>
public sealed record BotnetNodeQueryResult(
    int Index,
    int Level,
    int Ram,
    int Cores,
    double ProductionPerSecond,
    decimal? LevelUpgradeCost,
    decimal? RamUpgradeCost,
    decimal? CoresUpgradeCost);
