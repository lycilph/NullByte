using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Immutable projection of frequently changing game state.
/// Stable world data is obtained through purpose-specific queries instead.
/// </summary>
public sealed record GameDynamicView
{
    public GameDynamicView(
        decimal playerMoney,
        int discoveredServerCount,
        ImmutableDictionary<string, double> skillExperience,
        ImmutableDictionary<string, int> skillLevels,
        ImmutableArray<GameOperationView> operations,
        GameBotnetView botnet)
    {
        if (playerMoney < 0) throw new ArgumentOutOfRangeException(nameof(playerMoney));
        if (discoveredServerCount < 0) throw new ArgumentOutOfRangeException(nameof(discoveredServerCount));
        if (skillExperience is null) throw new ArgumentNullException(nameof(skillExperience));
        if (skillLevels is null) throw new ArgumentNullException(nameof(skillLevels));
        if (operations.IsDefault) throw new ArgumentException("The operation collection must be initialized.", nameof(operations));

        PlayerMoney = playerMoney;
        DiscoveredServerCount = discoveredServerCount;
        SkillExperience = skillExperience;
        SkillLevels = skillLevels;
        Operations = operations;
        BotnetTotalEarned = botnetTotalEarned;
        Botnet = botnet ?? throw new ArgumentNullException(nameof(botnet));
    }

    public decimal PlayerMoney { get; }
    public int DiscoveredServerCount { get; }
    public ImmutableDictionary<string, double> SkillExperience { get; }
    public ImmutableDictionary<string, int> SkillLevels { get; }
    public ImmutableArray<GameOperationView> Operations { get; }
    public double BotnetTotalEarned { get; }
    public GameBotnetView Botnet { get; }
}

/// <summary>Dynamic production and upgrade data for the current botnet.</summary>
public sealed record GameBotnetNodeView(
    int Index,
    int Level,
    int Ram,
    int Cores,
    double ProductionPerSecond,
    decimal? LevelUpgradeCost,
    decimal? RamUpgradeCost,
    decimal? CoresUpgradeCost);

public sealed record GameBotnetView(
    int NodeCount,
    double TotalEarned,
    double ProductionPerSecond,
    decimal NextNodeCost,
    ImmutableArray<GameBotnetNodeView> Nodes)
{
    public static GameBotnetView Empty { get; } = new(0, 0, 0, 1_000m, []);
}
