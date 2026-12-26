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
        IGameCommandContext context)
    {
        IServerStateView? target;
        if (command.Hostname is null)
        {
            target = context.Network.Get(context.Player.CurrentServer);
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

        if (!context.Player.HasDiscovered(target.Hostname))
        {
            return CommandResult<AnalyzeStartResult>.Rejected(
                "server-not-discovered",
                $"Server '{target.Hostname}' has not been discovered.");
        }

        var duration = TimeSpan.FromSeconds(context.Balance.AnalyzeDurationSeconds);
        var operation = context.Operations.Start(
            OperationType.Analyze,
            target.Hostname,
            1,
            duration,
            actor);
        return CommandResult<AnalyzeStartResult>.Success(
            new AnalyzeStartResult(operation.Id, target.Hostname, duration));
    }

    public static CommandResult<ScanResult> Handle(ScanCommand command, Actor actor, IGameCommandContext context)
    {
        var current = context.Network.Get(context.Player.CurrentServer);
        var neighbors = context.Network.GetConnectedServers(current.Hostname)
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var newlyDiscovered = new List<string>();

        foreach (var neighbor in neighbors)
        {
            if (context.Player.Discover(neighbor.Hostname))
                newlyDiscovered.Add(neighbor.Hostname);
        }

        if (newlyDiscovered.Count > 0)
            context.Emit(new ServersDiscovered(newlyDiscovered.ToImmutableArray()));

        return CommandResult<ScanResult>.Success(new ScanResult(
            current.Hostname,
            neighbors.Select(server => server.Hostname).ToImmutableArray(),
            newlyDiscovered.ToImmutableArray()));
    }

    public static CommandResult<string> Handle(ConnectCommand command, Actor actor, IGameCommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<string>.Rejected("invalid-target", "A server name is required.");

        if (!context.Chronicle.IsUnlocked(UnlockIds.RemoteConnect))
        {
            return CommandResult<string>.Rejected(
                "unlock-required",
                "Connecting requires the remote-connect unlock. Scan the current server first.");
        }

        var target = context.Network.Find(command.Hostname);
        if (target is null)
            return CommandResult<string>.Rejected("server-not-found", $"Unknown server: {command.Hostname.Trim()}");

        if (string.Equals(target.Hostname, context.Player.CurrentServer, StringComparison.OrdinalIgnoreCase))
            return CommandResult<string>.Rejected("already-connected", $"Already connected to {target.Hostname}.");

        if (!context.Player.HasDiscovered(target.Hostname))
            return CommandResult<string>.Rejected("server-not-discovered", $"Server '{target.Hostname}' has not been discovered.");

        if (!target.HasBackdoor && !context.Network.AreConnected(context.Player.CurrentServer, target.Hostname))
        {
            return CommandResult<string>.Rejected(
                "server-not-adjacent",
                $"Server '{target.Hostname}' is not directly connected to the current server.");
        }

        var previous = context.Player.CurrentServer;
        context.Player.CurrentServer = target.Hostname;
        context.Player.CurrentDirectory = string.Empty;
        context.Emit(new ServerConnected(target.Hostname, previous));
        return CommandResult<string>.Success(target.Hostname);
    }

    public static CommandResult<string> Handle(HomeCommand command, Actor actor, IGameCommandContext context)
    {
        var home = context.Player.HomeServer;
        if (!string.Equals(context.Player.CurrentServer, home, StringComparison.OrdinalIgnoreCase))
        {
            var previous = context.Player.CurrentServer;
            context.Player.CurrentServer = home;
            context.Player.CurrentDirectory = string.Empty;
            context.Emit(new ServerConnected(home, previous));
        }
        else if (context.Player.CurrentDirectory.Length > 0)
        {
            context.Player.CurrentDirectory = string.Empty;
            context.Emit(new WorkingDirectoryChanged(home, string.Empty));
        }

        return CommandResult<string>.Success(home);
    }

    public static CommandResult<NukeResult> Handle(NukeCommand command, Actor actor, IGameCommandContext context)
    {
        var target = context.Network.Get(context.Player.CurrentServer);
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

        target.GrantRootAccess();
        context.Emit(new RootAccessGranted(target.Hostname));
        return CommandResult<NukeResult>.Success(new NukeResult(target.Hostname));
    }

    public static NetworkOverviewView Handle(GetNetworkOverviewQuery query, IGameQueryContext context)
    {
        var discovered = context.Player.DiscoveredServers
            .Select(hostname => context.Network.Get(hostname))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var servers = discovered
            .Select(server => new NetworkServerSummaryView(
                server.Hostname,
                ConnectedDiscoveredHostnames(context, server.Hostname),
                string.Equals(server.Hostname, context.Player.CurrentServer, StringComparison.OrdinalIgnoreCase),
                server.HasRootAccess,
                server.HasBackdoor))
            .ToImmutableArray();

        return new NetworkOverviewView(discovered.Length, servers);
    }

    public static ServerDetailsView? Handle(GetServerDetailsQuery query, IGameQueryContext context)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = context.Network.Find(query.Hostname);
        if (server is null || !context.Player.HasDiscovered(server.Hostname))
            return null;

        return new ServerDetailsView(
            server.Hostname,
            server.Money,
            server.MaximumMoney,
            server.Security,
            server.MinimumSecurity,
            server.BaseDifficulty,
            server.RequiredHackingLevel,
            server.GrowthParameter,
            server.RamGb,
            string.Equals(server.Hostname, context.Player.CurrentServer, StringComparison.OrdinalIgnoreCase),
            ConnectedDiscoveredHostnames(context, server.Hostname),
            server.SupportedPorts,
            server.OpenPorts,
            server.RequiredPorts,
            server.HasRootAccess,
            server.HasBackdoor);
    }

    private static ImmutableArray<string> ConnectedDiscoveredHostnames(IGameQueryContext context, string hostname) =>
        context.Network.GetConnectedServers(hostname)
            .Where(server => context.Player.HasDiscovered(server.Hostname))
            .Select(server => server.Hostname)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToImmutableArray();
}
