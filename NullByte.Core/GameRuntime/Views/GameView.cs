using System.Collections.Immutable;
using System.Diagnostics;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>Immutable snapshot of the latest published game state.</summary>
[DebuggerDisplay("$={PlayerMoney,nq} | Servers={Servers.Length} | Operations={Operations.Length}")]
public sealed record GameView
{
    public GameView(
        decimal playerMoney,
        ImmutableArray<GameServerView> servers,
        ImmutableArray<GameOperationView> operations = default,
        string? homeServerId = null,
        string? currentServerId = null,
        ImmutableArray<string> discoveredServerIds = default,
        ImmutableArray<GameServerView> allServers = default,
        ImmutableDictionary<string, double>? skillExperience = null,
        ImmutableDictionary<string, int>? skillLevels = null,
        ImmutableArray<GameFileView> files = default,
        string currentDirectory = "",
        GameBotnetView? botnet = null)
    {
        if (playerMoney < 0) throw new ArgumentOutOfRangeException(nameof(playerMoney));
        if (servers.IsDefault) throw new ArgumentException("The server collection must be initialized.", nameof(servers));
        PlayerMoney = playerMoney;
        Servers = servers;
        Operations = operations.IsDefault ? [] : operations;
        HomeServerId = homeServerId;
        CurrentServerId = currentServerId;
        DiscoveredServerIds = discoveredServerIds.IsDefault ? [] : discoveredServerIds;
        AllServers = allServers.IsDefault ? servers : allServers;
        SkillExperience = skillExperience ?? ImmutableDictionary<string, double>.Empty;
        SkillLevels = skillLevels ?? ImmutableDictionary<string, int>.Empty;
        Files = files.IsDefault ? [] : files;
        CurrentDirectory = currentDirectory;
        Botnet = botnet ?? GameBotnetView.Empty;
    }

    public decimal PlayerMoney { get; }
    public string? HomeServerId { get; }
    public string? CurrentServerId { get; }
    public ImmutableArray<string> DiscoveredServerIds { get; }
    public ImmutableArray<GameServerView> DiscoveredServers => Servers;
    public ImmutableArray<GameServerView> Servers { get; }
    internal ImmutableArray<GameServerView> AllServers { get; }
    public ImmutableArray<GameOperationView> Operations { get; }
    public ImmutableDictionary<string, double> SkillExperience { get; }
    public ImmutableDictionary<string, int> SkillLevels { get; }
    public ImmutableArray<GameFileView> Files { get; }
    internal ImmutableArray<GameFileView> AllFiles { get; init; } = [];
    public string CurrentDirectory { get; }
    public GameBotnetView Botnet { get; }
}

public sealed record GameBotnetNodeView(int Index, int Level, int Ram, int Cores, double ProductionPerSecond, decimal? LevelUpgradeCost, decimal? RamUpgradeCost, decimal? CoresUpgradeCost);

public sealed record GameBotnetView(int NodeCount, double TotalEarned, double ProductionPerSecond, decimal NextNodeCost, System.Collections.Immutable.ImmutableArray<GameBotnetNodeView> Nodes)
{
    public static GameBotnetView Empty { get; } = new(0, 0, 0, 1_000m, []);
}
