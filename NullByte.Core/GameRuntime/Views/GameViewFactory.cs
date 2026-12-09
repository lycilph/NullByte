using System.Collections.Immutable;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>Projects authoritative game state into an immutable snapshot on the owner thread.</summary>
internal static class GameViewFactory
{
    public static GameView Create(
        GameState state,
        IReadOnlyList<ITimedOperation> activeOperations,
        SkillFormulas skillFormulas,
        BotnetFormulas botnetFormulas)
    {
        var discoveredServerIds = state.Player.DiscoveredServerIds.ToHashSet();
        var allServers = state.Network.Servers
            .OrderBy(server => server.Id.ToString(), StringComparer.Ordinal)
            .Select(server => new GameServerView(
                server.Id.ToString(),
                server.Hostname,
                server.Money,
                server.MaximumMoney,
                server.Security,
                server.MinimumSecurity,
                server.RamGb,
                server.HasRootAccess,
                state.Network.GetConnectedServers(server.Id)
                    .OrderBy(connected => connected.Id.ToString(), StringComparer.Ordinal)
                    .Select(connected => connected.Id.ToString())
                    .ToImmutableArray(),
                server.BaseDifficulty,
                server.RequiredHackingLevel,
                server.GrowthParameter,
                server.HasBackdoor))
            .ToImmutableArray();
        var servers = allServers
            .Where(server => discoveredServerIds.Contains(new NullByte.Domain.Networking.ServerId(Guid.Parse(server.Id))))
            .Select(server => server with
            {
                ConnectedServerIds = server.ConnectedServerIds
                    .Where(connectedId => discoveredServerIds.Contains(
                        new NullByte.Domain.Networking.ServerId(Guid.Parse(connectedId))))
                    .ToImmutableArray()
            })
            .ToImmutableArray();

        var operations = activeOperations
            .Select(operation => new GameOperationView(
                operation.Id, operation.Type, operation.Target, operation.Owner, operation.Elapsed, operation.Duration))
            .OrderBy(operation => operation.Id, StringComparer.Ordinal)
            .ToImmutableArray();

        var skillExperience = Enum.GetValues<SkillKind>()
            .ToImmutableDictionary(kind => kind.ToString(), kind => state.Player.Skills.GetExperience(kind));
        var skillLevels = Enum.GetValues<SkillKind>()
            .ToImmutableDictionary(
                kind => kind.ToString(),
                kind => skillFormulas.CalculateLevel(kind, state.Player.Skills.GetExperience(kind)));

        var allFiles = state.Network.Servers.SelectMany(server =>
            state.FileSystem.ListDirectories(server.Id).Select(path => new GameFileView(server.Id.ToString(), path, true))
                .Concat(state.FileSystem.ListFiles(server.Id).Select(path =>
                {
                    state.FileSystem.TryReadFile(server.Id, path, out var content);
                    state.FileSystem.TryGetFileTimes(server.Id, path, out var times);
                    return new GameFileView(server.Id.ToString(), path, false, content, times.Created, times.Modified);
                }))).ToImmutableArray();

        var botnetNodes = state.Botnet.Nodes.Select((node, index) => new GameBotnetNodeView(index, node.Level, node.Ram, node.Cores, botnetFormulas.CalculateNodeProduction(node), ToMoney(botnetFormulas.CalculateUpgradeCost(node, NullByte.Domain.Botnet.BotnetUpgradeKind.Level)), ToMoney(botnetFormulas.CalculateUpgradeCost(node, NullByte.Domain.Botnet.BotnetUpgradeKind.Ram)), ToMoney(botnetFormulas.CalculateUpgradeCost(node, NullByte.Domain.Botnet.BotnetUpgradeKind.Cores)))).ToImmutableArray();
        var botnetView = new GameBotnetView(state.Botnet.NodeCount, state.Botnet.TotalEarned, botnetFormulas.CalculateTotalProduction(state.Botnet), ToMoney(botnetFormulas.CalculateNodePurchaseCost(state.Botnet.NodeCount)) ?? decimal.MaxValue, botnetNodes);
        var currentServerId = state.Player.CurrentServerId?.ToString();
        return new GameView(
            state.Player.Money,
            servers,
            operations,
            state.Player.HomeServerId?.ToString(),
            state.Player.CurrentServerId?.ToString(),
            state.Player.DiscoveredServerIds.Select(id => id.ToString())
                .OrderBy(id => id, StringComparer.Ordinal).ToImmutableArray(),
            allServers,
            skillExperience,
            skillLevels,
            allFiles.Where(file => file.ServerId == currentServerId).ToImmutableArray(),
            state.Player.CurrentDirectory,
            botnetView)
        {
            AllFiles = allFiles
        };
    }

    private static decimal? ToMoney(double? amount)
    {
        if (amount is null) return null;
        if (!double.IsFinite(amount.Value) || amount.Value < 0 || amount.Value > (double)decimal.MaxValue) return null;
        try { return checked((decimal)amount.Value); }
        catch (OverflowException) { return null; }
    }
}
