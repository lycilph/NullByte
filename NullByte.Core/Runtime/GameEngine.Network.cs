using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private static readonly TimeSpan AnalyzeDuration = TimeSpan.FromSeconds(2);

    private CommandResult<AnalyzeStartResult> Handle(AnalyzeCommand command, Actor actor)
    {
        ServerState? target;
        if (command.Hostname is null)
        {
            target = state.Network.Get(state.Player.CurrentServer);
        }
        else
        {
            target = state.Network.Find(command.Hostname);
            if (target is null)
            {
                return CommandResult<AnalyzeStartResult>.Rejected(
                    "server-not-found",
                    $"No server named '{command.Hostname}' was found.");
            }
        }

        if (!state.Player.HasDiscovered(target.Hostname))
        {
            return CommandResult<AnalyzeStartResult>.Rejected(
                "server-not-discovered",
                $"Server '{target.Hostname}' has not been discovered.");
        }

        var operation = state.Operations.Start(
            OperationType.Analyze,
            target.Hostname,
            1,
            AnalyzeDuration,
            actor);
        return CommandResult<AnalyzeStartResult>.Success(
            new AnalyzeStartResult(operation.Id, target.Hostname, AnalyzeDuration));
    }

    private CommandResult<ScanResult> Handle(ScanCommand command, Actor actor)
    {
        var current = state.Network.Get(state.Player.CurrentServer);
        var neighbors = state.Network.GetConnectedServers(current.Hostname)
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        var newlyDiscovered = new List<string>();

        foreach (var neighbor in neighbors)
        {
            if (state.Player.Discover(neighbor.Hostname))
                newlyDiscovered.Add(neighbor.Hostname);
        }

        if (newlyDiscovered.Count > 0)
            Emit(new ServersDiscovered(newlyDiscovered.ToImmutableArray()));

        return CommandResult<ScanResult>.Success(new ScanResult(
            current.Hostname,
            neighbors.Select(server => server.Hostname).ToImmutableArray(),
            newlyDiscovered.ToImmutableArray()));
    }

    private CommandResult<string> Handle(ConnectCommand command, Actor actor)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<string>.Rejected("invalid-target", "A server name is required.");

        if (!state.Progression.IsUnlocked(UnlockIds.RemoteConnect))
        {
            return CommandResult<string>.Rejected(
                "unlock-required",
                "Connecting requires the remote-connect unlock. Scan the current server first.");
        }

        var target = state.Network.Find(command.Hostname);
        if (target is null)
            return CommandResult<string>.Rejected("server-not-found", $"Unknown server: {command.Hostname.Trim()}");

        if (string.Equals(target.Hostname, state.Player.CurrentServer, StringComparison.OrdinalIgnoreCase))
            return CommandResult<string>.Rejected("already-connected", $"Already connected to {target.Hostname}.");

        if (!state.Player.HasDiscovered(target.Hostname))
            return CommandResult<string>.Rejected("server-not-discovered", $"Server '{target.Hostname}' has not been discovered.");

        if (!target.HasBackdoor && !state.Network.AreConnected(state.Player.CurrentServer, target.Hostname))
        {
            return CommandResult<string>.Rejected(
                "server-not-adjacent",
                $"Server '{target.Hostname}' is not directly connected to the current server.");
        }

        var previous = state.Player.CurrentServer;
        state.Player.CurrentServer = target.Hostname;
        state.Player.CurrentDirectory = string.Empty;
        Emit(new ServerConnected(target.Hostname, previous));
        return CommandResult<string>.Success(target.Hostname);
    }

    private CommandResult<string> Handle(HomeCommand command, Actor actor)
    {
        var home = state.Player.HomeServer;
        if (!string.Equals(state.Player.CurrentServer, home, StringComparison.OrdinalIgnoreCase))
        {
            var previous = state.Player.CurrentServer;
            state.Player.CurrentServer = home;
            state.Player.CurrentDirectory = string.Empty;
            Emit(new ServerConnected(home, previous));
        }
        else if (state.Player.CurrentDirectory.Length > 0)
        {
            state.Player.CurrentDirectory = string.Empty;
            Emit(new WorkingDirectoryChanged(home, string.Empty));
        }

        return CommandResult<string>.Success(home);
    }

    private void ResolveAnalyze(OperationState operation)
    {
        var target = state.Network.Get(operation.TargetHostname);
        var ports = target.SupportedPorts
            .OrderBy(port => port)
            .Select(port => new AnalyzePortStatus(port, target.HasPortOpen(port)))
            .ToImmutableArray();
        Emit(new AnalyzeCompleted(
            operation.Id,
            new AnalyzeResult(
                target.Hostname,
                target.HasRootAccess,
                target.HasBackdoor,
                target.RequiredPorts,
                ports,
                target.Money,
                target.MaximumMoney,
                target.Security,
                target.MinimumSecurity,
                target.RequiredHackingLevel,
                target.GrowthParameter,
                target.BaseDifficulty,
                target.RamGb)));
    }

    private CommandResult<NukeResult> Handle(NukeCommand command, Actor actor)
    {
        var target = state.Network.Get(state.Player.CurrentServer);
        if (target.MaximumMoney <= 0 || target.BaseDifficulty <= 0)
        {
            return CommandResult<NukeResult>.Rejected(
                "server-not-hackable",
                $"Server '{target.Hostname}' cannot be nuked.");
        }
        if (target.HasRootAccess)
            return CommandResult<NukeResult>.Rejected("already-rooted", $"Root access is already available on {target.Hostname}.");

        var level = state.GetHackingLevel();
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
        Emit(new RootAccessGranted(target.Hostname));
        return CommandResult<NukeResult>.Success(new NukeResult(target.Hostname));
    }

    private NetworkOverviewView Handle(GetNetworkOverviewQuery query)
    {
        var discovered = state.Player.DiscoveredServers
            .Select(hostname => state.Network.Get(hostname))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var servers = discovered
            .Select(server => new NetworkServerSummaryView(
                server.Hostname,
                ConnectedDiscoveredHostnames(server.Hostname),
                string.Equals(server.Hostname, state.Player.CurrentServer, StringComparison.OrdinalIgnoreCase),
                server.HasRootAccess,
                server.HasBackdoor))
            .ToImmutableArray();

        return new NetworkOverviewView(discovered.Length, servers);
    }

    private ServerDetailsView? Handle(GetServerDetailsQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = state.Network.Find(query.Hostname);
        if (server is null || !state.Player.HasDiscovered(server.Hostname))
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
            string.Equals(server.Hostname, state.Player.CurrentServer, StringComparison.OrdinalIgnoreCase),
            ConnectedDiscoveredHostnames(server.Hostname),
            server.SupportedPorts,
            server.OpenPorts,
            server.RequiredPorts,
            server.HasRootAccess,
            server.HasBackdoor);
    }

    private ImmutableArray<string> ConnectedDiscoveredHostnames(string hostname) =>
        state.Network.GetConnectedServers(hostname)
            .Where(server => state.Player.HasDiscovered(server.Hostname))
            .Select(server => server.Hostname)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToImmutableArray();
}
