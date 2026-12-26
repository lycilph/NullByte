using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

internal sealed class NetworkState : INetworkStateView
{
    private readonly Dictionary<ServerId, ServerState> servers = [];
    private readonly Dictionary<string, ServerId> hostnames = new(StringComparer.OrdinalIgnoreCase);
    private readonly ServerId homeServerId;

    public NetworkState(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        homeServerId = setup.HomeServerId;
        foreach (var definition in setup.Servers)
            AddServer(definition, isCloudServer: false);

        foreach (var link in setup.Connections)
            Connect(link.From, link.To);
    }

    public IReadOnlyCollection<ServerState> Servers => servers.Values.ToArray();

    IReadOnlyCollection<IServerStateView> INetworkStateView.Servers =>
        servers.Values.Cast<IServerStateView>().ToArray();

    internal ServerState AddCloudServer(ServerDefinition definition) =>
        AddServer(definition, isCloudServer: true);

    internal void Connect(ServerId first, ServerId second)
    {
        if (first == second)
            throw new ArgumentException("A server cannot connect to itself.", nameof(second));
        var from = Get(first);
        var to = Get(second);
        from.Connections.Add(to.Id);
        to.Connections.Add(from.Id);
    }

    internal void Rename(ServerId serverId, string hostname)
    {
        var server = Get(serverId);
        if (hostnames.TryGetValue(hostname, out var existing) && existing != serverId)
            throw new InvalidOperationException($"Hostname '{hostname}' is already in use.");
        hostnames.Remove(server.Hostname);
        server.Rename(hostname);
        hostnames.Add(hostname, serverId);
    }

    internal static void ValidateSnapshot(
        ImmutableArray<SnapshotServer> snapshot,
        SnapshotValidationContext context)
    {
        if (snapshot.IsDefault)
            throw new ArgumentException("Save snapshot is missing server state.");

        var authored = context.Setup.Servers.ToDictionary(definition => definition.Id);
        var seenIds = new HashSet<ServerId>();
        var seenHostnames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cloudCount = 0;

        foreach (var server in snapshot)
        {
            if (server is null)
                throw new ArgumentException("Save snapshot contains a null server entry.");
            if (!server.ServerId.IsValid)
                throw new ArgumentException("Save snapshot contains an invalid server ID.");
            if (!seenIds.Add(server.ServerId))
                throw new ArgumentException($"Save snapshot contains duplicate server ID '{server.ServerId}'.");
            if (string.IsNullOrWhiteSpace(server.Hostname) || server.Hostname != server.Hostname.Trim())
                throw new ArgumentException($"Save snapshot contains invalid hostname '{server.Hostname}'.");
            if (!seenHostnames.Add(server.Hostname))
                throw new ArgumentException($"Save snapshot contains duplicate server hostname '{server.Hostname}'.");

            ServerDefinition definition;
            if (authored.TryGetValue(server.ServerId, out var authoredDefinition))
            {
                if (server.IsCloudServer)
                {
                    throw new ArgumentException(
                        $"Save snapshot marks authored server '{server.ServerId}' as a cloud server.");
                }
                if (!string.Equals(server.Hostname, authoredDefinition.Hostname, StringComparison.Ordinal))
                {
                    throw new ArgumentException(
                        $"Save snapshot hostname '{server.Hostname}' does not match server '{server.ServerId}'.");
                }
                if (server.RamGb != authoredDefinition.RamGb)
                {
                    throw new ArgumentException(
                        $"Save snapshot RAM for authored server '{server.ServerId}' does not match the game setup.");
                }
                definition = authoredDefinition;
            }
            else
            {
                if (!server.IsCloudServer)
                    throw new ArgumentException($"Save snapshot references unknown server '{server.ServerId}'.");
                cloudCount++;
                if (cloudCount > context.Setup.Balance.CloudServerMaxCount)
                {
                    throw new ArgumentException(
                        $"Save snapshot contains {cloudCount} cloud servers, exceeding the configured maximum of {context.Setup.Balance.CloudServerMaxCount}.");
                }
                if (!CloudServerFormulas.TryGetTierIndex(server.RamGb, out var tierIndex))
                    throw new ArgumentException($"Save snapshot cloud server '{server.ServerId}' has unsupported RAM '{server.RamGb}'.");
                if (server.Money != 0m)
                    throw new ArgumentException($"Save snapshot cloud server '{server.ServerId}' must have zero money.");
                if (server.Security != 1d)
                    throw new ArgumentException($"Save snapshot cloud server '{server.ServerId}' must have security 1.");
                if (!server.HasRootAccess)
                    throw new ArgumentException($"Save snapshot cloud server '{server.ServerId}' must be rooted.");
                if (server.HasBackdoor)
                    throw new ArgumentException($"Save snapshot cloud server '{server.ServerId}' cannot start with a backdoor.");

                definition = CloudServerFormulas.CreateDefinition(
                    server.ServerId,
                    server.Hostname,
                    CloudServerFormulas.RamTiers[tierIndex]);
                context.RegisterServerDefinition(definition);
            }

            ValidateMutableState(server, definition);
        }

        if (seenIds.Count != authored.Count + cloudCount)
            throw new ArgumentException("Save snapshot is missing state for one or more servers.");
        foreach (var definition in authored.Values)
        {
            if (!seenIds.Contains(definition.Id))
                throw new ArgumentException($"Save snapshot is missing state for server '{definition.Id}'.");
        }
    }

    private static void ValidateMutableState(SnapshotServer server, ServerDefinition definition)
    {
        if (server.Money < 0m || server.Money > definition.MaximumMoney)
            throw new ArgumentException($"Saved money for server '{server.ServerId}' is out of range.");
        if (!double.IsFinite(server.Security) ||
            server.Security < definition.MinimumSecurity ||
            server.Security > 100d)
        {
            throw new ArgumentException($"Saved security for server '{server.ServerId}' is out of range.");
        }
        if (server.OpenPorts.IsDefault)
            throw new ArgumentException($"Save snapshot is missing open ports for server '{server.ServerId}'.");

        var supported = definition.SupportedPorts.IsDefault
            ? []
            : definition.SupportedPorts.ToHashSet();
        var openPorts = new HashSet<ServerPort>();
        foreach (var port in server.OpenPorts)
        {
            if (!Enum.IsDefined(port))
                throw new ArgumentException($"Saved port for server '{server.ServerId}' is unknown.");
            if (!supported.Contains(port))
                throw new ArgumentException($"Saved port '{port}' is not supported by server '{server.ServerId}'.");
            if (!openPorts.Add(port))
                throw new ArgumentException($"Save snapshot contains duplicate port '{port}' for server '{server.ServerId}'.");
        }
        if (server.HasBackdoor && !server.HasRootAccess)
            throw new ArgumentException($"Saved server '{server.ServerId}' has a backdoor without root access.");
    }

    public ImmutableArray<SnapshotServer> Capture() =>
        servers.Values
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .ThenBy(server => server.Id.Value, StringComparer.Ordinal)
            .Select(server => new SnapshotServer(
                server.Id,
                server.Hostname,
                server.IsCloudServer,
                server.RamGb,
                server.Money,
                server.Security,
                server.OpenPorts,
                server.HasRootAccess,
                server.HasBackdoor))
            .ToImmutableArray();

    public void Restore(ImmutableArray<SnapshotServer> snapshot)
    {
        foreach (var saved in snapshot)
        {
            ServerState server;
            if (saved.IsCloudServer)
            {
                var definition = CloudServerFormulas.CreateDefinition(
                    saved.ServerId,
                    saved.Hostname,
                    (int)saved.RamGb);
                server = AddServer(definition, isCloudServer: true);
                Connect(homeServerId, server.Id);
            }
            else
            {
                server = Get(saved.ServerId);
            }

            server.Restore(saved);
        }
    }

    public ServerState? Find(ServerId serverId) =>
        servers.TryGetValue(serverId, out var server) ? server : null;

    public ServerState Get(ServerId serverId) =>
        Find(serverId) ?? throw new KeyNotFoundException($"Server '{serverId}' was not found.");

    public ServerState? Find(string? hostname) =>
        !string.IsNullOrWhiteSpace(hostname) &&
        hostnames.TryGetValue(hostname.Trim(), out var serverId) &&
        servers.TryGetValue(serverId, out var server)
            ? server
            : null;

    public ServerState Get(string hostname) =>
        Find(hostname) ?? throw new KeyNotFoundException($"Server '{hostname}' was not found.");

    public bool AreConnected(ServerId first, ServerId second) =>
        Get(first).Connections.Contains(second);

    public IEnumerable<ServerState> GetConnectedServers(ServerId serverId)
    {
        var server = Get(serverId);
        return server.Connections.Select(Get);
    }

    private ServerState AddServer(ServerDefinition definition, bool isCloudServer)
    {
        if (servers.ContainsKey(definition.Id))
            throw new ArgumentException($"Server ID '{definition.Id}' is already registered.", nameof(definition));
        if (hostnames.ContainsKey(definition.Hostname))
            throw new ArgumentException($"Server hostname '{definition.Hostname}' is already registered.", nameof(definition));

        var server = new ServerState(definition, isCloudServer);
        servers.Add(server.Id, server);
        hostnames.Add(server.Hostname, server.Id);
        return server;
    }

    IServerStateView? INetworkStateView.Find(ServerId serverId) => Find(serverId);

    IServerStateView? INetworkStateView.Find(string hostname) => Find(hostname);

    IServerStateView INetworkStateView.Get(ServerId serverId) => Get(serverId);

    IServerStateView INetworkStateView.Get(string hostname) => Get(hostname);

    bool INetworkStateView.AreConnected(ServerId first, ServerId second) => AreConnected(first, second);

    IEnumerable<IServerStateView> INetworkStateView.GetConnectedServers(ServerId serverId) =>
        GetConnectedServers(serverId);
}
