using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

internal static class NetworkHandlers
{
    public static CommandResult<AnalyzeStartResult> Handle(
        AnalyzeCommand command,
        Actor actor,
        IGameContext context)
    {
        IServerStateView? target;
        if (command.Hostname is null)
        {
            target = context.Network.Get(context.Player.CurrentServerId);
        }
        else
        {
            target = context.Network.Find(command.Hostname);
            if (target is null)
            {
                return CommandResult<AnalyzeStartResult>.Rejected(
                    "server-not-found",
                    $"No server named '{command.Hostname}' was found.");
            }
        }

        if (!context.Player.HasDiscovered(target.Id))
        {
            return CommandResult<AnalyzeStartResult>.Rejected(
                "server-not-discovered",
                $"Server '{target.Hostname}' has not been discovered.");
        }

        var duration = TimeSpan.FromSeconds(context.Balance.AnalyzeDurationSeconds);
        var operation = context.Operations.Start(
            OperationType.Analyze,
            target.Id,
            1,
            duration,
            actor);
        return CommandResult<AnalyzeStartResult>.Success(
            new AnalyzeStartResult(operation.Id, target.Hostname, duration));
    }

    public static CommandResult<ScanResult> Handle(ScanCommand command, Actor actor, IGameContext context)
    {
        var current = context.Network.Get(context.Player.CurrentServerId);
        var neighbors = context.Network.GetConnectedServers(current.Id)
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var newlyDiscovered = new List<string>();

        foreach (var neighbor in neighbors)
        {
            if (context.Player.Discover(neighbor.Id))
                newlyDiscovered.Add(neighbor.Hostname);
        }

        if (newlyDiscovered.Count > 0)
            context.Emit(new ServersDiscovered(newlyDiscovered.ToImmutableArray()));

        return CommandResult<ScanResult>.Success(new ScanResult(
            current.Hostname,
            neighbors.Select(server => server.Hostname).ToImmutableArray(),
            newlyDiscovered.ToImmutableArray()));
    }

    public static CommandResult<string> Handle(ConnectCommand command, Actor actor, IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<string>.Rejected("invalid-target", "A server name is required.");

        var target = context.Network.Find(command.Hostname);
        if (target is null)
            return CommandResult<string>.Rejected("server-not-found", $"Unknown server: {command.Hostname.Trim()}");

        if (target.Id == context.Player.CurrentServerId)
            return CommandResult<string>.Rejected("already-connected", $"Already connected to {target.Hostname}.");

        if (!context.Player.HasDiscovered(target.Id))
            return CommandResult<string>.Rejected("server-not-discovered", $"Server '{target.Hostname}' has not been discovered.");

        if (!target.HasBackdoor && !context.Network.AreConnected(context.Player.CurrentServerId, target.Id))
        {
            return CommandResult<string>.Rejected(
                "server-not-adjacent",
                $"Server '{target.Hostname}' is not directly connected to the current server.");
        }

        var previous = context.Network.Get(context.Player.CurrentServerId).Hostname;
        context.Player.CurrentServerId = target.Id;
        context.Player.CurrentDirectory = string.Empty;
        context.Emit(new ServerConnected(target.Hostname, previous));
        return CommandResult<string>.Success(target.Hostname);
    }

    public static CommandResult<string> Handle(HomeCommand command, Actor actor, IGameContext context)
    {
        var home = context.Network.Get(context.Player.HomeServerId);
        if (context.Player.CurrentServerId != home.Id)
        {
            var previous = context.Network.Get(context.Player.CurrentServerId).Hostname;
            context.Player.CurrentServerId = home.Id;
            context.Player.CurrentDirectory = string.Empty;
            context.Emit(new ServerConnected(home.Hostname, previous));
        }
        else if (context.Player.CurrentDirectory.Length > 0)
        {
            context.Player.CurrentDirectory = string.Empty;
            context.Emit(new WorkingDirectoryChanged(home.Hostname, string.Empty));
        }

        return CommandResult<string>.Success(home.Hostname);
    }

    public static CommandResult<NukeResult> Handle(NukeCommand command, Actor actor, IGameContext context)
    {
        if (!ServerTargetResolver.TryResolve(context, command.Hostname, out var target, out var rejectionCode, out var rejectionMessage))
            return CommandResult<NukeResult>.Rejected(rejectionCode, rejectionMessage);

        if (target.MaximumMoney <= 0 || target.BaseDifficulty <= 0)
        {
            return CommandResult<NukeResult>.Rejected(
                "server-not-hackable",
                $"Server '{target.Hostname}' cannot be nuked.");
        }
        if (target.HasRootAccess)
            return CommandResult<NukeResult>.Rejected("already-rooted", $"Root access is already available on {target.Hostname}.");

        var level = context.GetHackingLevel();
        if (level < target.RequiredHackingLevel)
        {
            return CommandResult<NukeResult>.Rejected(
                "hacking-level-too-low",
                $"Hacking level {target.RequiredHackingLevel} is required to nuke {target.Hostname}.");
        }
        if (target.OpenPorts.Length < target.RequiredPorts)
        {
            return CommandResult<NukeResult>.Rejected(
                "not-enough-open-ports",
                $"Server '{target.Hostname}' requires {target.RequiredPorts} open port(s); {target.OpenPorts.Length} are open.");
        }
        if (!context.IsCapabilityAvailable(UnlockIds.ActionNuke))
        {
            return CommandResult<NukeResult>.Rejected(
                "unlock-required",
                "NUKE requires the action.nuke unlock.");
        }

        target.GrantRootAccess();
        context.Emit(new RootAccessGranted(target.Hostname));
        return CommandResult<NukeResult>.Success(new NukeResult(target.Hostname));
    }

    public static NetworkOverviewQueryResult Handle(GetNetworkOverviewQuery query, IGameContext context)
    {
        var discovered = context.Player.DiscoveredServers
            .Select(serverId => context.Network.Get(serverId))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var currentServerId = context.Player.CurrentServerId;

        var servers = discovered
            .Select(server => new NetworkServerSummaryQueryResult(
                server.Id,
                server.Hostname,
                ConnectedDiscoveredHostnames(context, server.Id),
                server.Id == currentServerId,
                server.HasRootAccess,
                server.HasBackdoor,
                server.OpenPorts.Length,
                server.RequiredPorts,
                server.Id != currentServerId
                && (server.HasBackdoor || context.Network.AreConnected(currentServerId, server.Id))))
            .ToImmutableArray();

        return new NetworkOverviewQueryResult(discovered.Length, servers);
    }

    public static ServerDetailsQueryResult? Handle(GetServerDetailsQuery query, IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = context.Network.Find(query.Hostname);
        if (server is null || !context.Player.HasDiscovered(server.Id))
            return null;

        return CreateServerDetails(context, server);
    }

    public static ServerDetailsQueryResult? Handle(GetServerDetailsByIdQuery query, IGameContext context)
    {
        if (!query.ServerId.IsValid)
            return null;

        var server = context.Network.Find(query.ServerId);
        if (server is null || !context.Player.HasDiscovered(server.Id))
            return null;

        return CreateServerDetails(context, server);
    }

    private static ServerDetailsQueryResult CreateServerDetails(IGameContext context, ServerState server) =>
        new(
            server.Id,
            server.Hostname,
            server.Money,
            server.MaximumMoney,
            server.Security,
            server.MinimumSecurity,
            server.BaseDifficulty,
            server.RequiredHackingLevel,
            server.GrowthParameter,
            server.RamGb,
            server.Id == context.Player.CurrentServerId,
            ConnectedDiscoveredHostnames(context, server.Id),
            server.SupportedPorts,
            server.OpenPorts,
            server.RequiredPorts,
            server.HasRootAccess,
            server.HasBackdoor);

    private static ImmutableArray<string> ConnectedDiscoveredHostnames(IGameContext context, ServerId serverId) =>
        context.Network.GetConnectedServers(serverId)
            .Where(server => context.Player.HasDiscovered(server.Id))
            .Select(server => server.Hostname)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToImmutableArray();
}
