using System.Collections.Immutable;

namespace NullByte.Core.Persistence.Capture;

/// <summary>Projects a published runtime view and clock checkpoint into the durable save model.</summary>
public static class GameSaveSnapshotFactory
{
    public static GameSaveSnapshot Create(
        DateTimeOffset gameCreatedAt,
        GameView view,
        GameClockRestoreState clockState,
        ulong? randomState = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(clockState);

        var servers = view.AllServers
            .Select(server => new GameSaveServerSnapshot(
                Guid.Parse(server.Id),
                server.Hostname,
                server.Money,
                server.MaximumMoney,
                server.MinimumSecurity,
                server.Security,
                server.RamGb,
                server.HasRootAccess)
            {
                BaseDifficulty = server.BaseDifficulty,
                RequiredHackingLevel = server.RequiredHackingLevel,
                GrowthParameter = server.GrowthParameter,
                HasBackdoor = server.HasBackdoor
            })
            .ToImmutableArray();

        var connections = view.AllServers
            .SelectMany(server => server.ConnectedServerIds
                .Where(connectedId => StringComparer.Ordinal.Compare(server.Id, connectedId) < 0)
                .Select(connectedId => new GameSaveConnectionSnapshot(Guid.Parse(server.Id), Guid.Parse(connectedId))))
            .ToImmutableArray();

        return new GameSaveSnapshot(
            gameCreatedAt,
            view.PlayerMoney,
            clockState.SimulationTime,
            clockState.AccumulatedTime,
            clockState.SimulationTick,
            clockState.SpeedMultiplier,
            servers,
            connections,
            string.Empty,
            string.Empty,
            randomState)
        {
            HomeServerId = view.HomeServerId is null ? null : Guid.Parse(view.HomeServerId),
            CurrentServerId = view.CurrentServerId is null ? null : Guid.Parse(view.CurrentServerId),
            DiscoveredServerIds = view.DiscoveredServerIds.Select(Guid.Parse).ToImmutableArray(),
            PlayerSkillExperience = view.SkillExperience,
            Files = view.AllFiles.Where(file => !file.IsDirectory).Select(file => new GameSaveFileSnapshot(
                Guid.Parse(file.ServerId), file.Path, file.Content!, file.Created, file.Modified)).ToImmutableArray(),
            Directories = view.AllFiles.Where(file => file.IsDirectory).Select(file => new GameSaveDirectorySnapshot(
                Guid.Parse(file.ServerId), file.Path)).ToImmutableArray(),
            PlayerWorkingDirectory = view.CurrentDirectory,
            BotnetTotalEarned = view.Botnet.TotalEarned,
            BotnetNodes = view.Botnet.Nodes.Select(node => new GameSaveBotnetNodeSnapshot(node.Level, node.Ram, node.Cores)).ToImmutableArray()
        };
    }
}
