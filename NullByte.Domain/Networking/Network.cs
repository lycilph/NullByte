using System.Diagnostics;

namespace NullByte.Domain.Networking;

[DebuggerDisplay("{servers.Count} servers, {connections.Count} connection sets")]
public sealed class Network
{
    private readonly Dictionary<ServerId, Server> servers = [];
    private readonly Dictionary<string, ServerId> serverIdsByHostname = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<ServerId, HashSet<ServerId>> connections = [];

    public IReadOnlyCollection<Server> Servers => servers.Values.ToArray();

    public void AddServer(Server server)
    {
        ArgumentNullException.ThrowIfNull(server);

        if (servers.ContainsKey(server.Id))
            throw new InvalidOperationException($"A server with ID '{server.Id}' already exists.");

        if (serverIdsByHostname.ContainsKey(server.Hostname))
            throw new InvalidOperationException($"A server with hostname '{server.Hostname}' already exists.");

        servers.Add(server.Id, server);
        serverIdsByHostname.Add(server.Hostname, server.Id);
        connections.Add(server.Id, []);
    }

    public bool Contains(ServerId serverId) => servers.ContainsKey(serverId);

    public Server GetServer(ServerId serverId) =>
        servers.TryGetValue(serverId, out var server)
            ? server
            : throw new KeyNotFoundException($"Server '{serverId}' was not found.");

    public Server? FindByHostname(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);

        return serverIdsByHostname.TryGetValue(hostname.Trim(), out var serverId)
            ? servers[serverId]
            : null;
    }

    public void RenameServer(ServerId serverId, string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var normalizedHostname = hostname.Trim();

        if (serverIdsByHostname.TryGetValue(normalizedHostname, out var existingId) && existingId != serverId)
            throw new InvalidOperationException($"A server with hostname '{normalizedHostname}' already exists.");

        var server = GetServer(serverId);
        serverIdsByHostname.Remove(server.Hostname);
        server.Rename(normalizedHostname);
        serverIdsByHostname.Add(server.Hostname, serverId);
    }

    public void Connect(ServerId first, ServerId second)
    {
        if (first == second)
            throw new ArgumentException("A server cannot connect to itself.", nameof(second));

        EnsureServerExists(first);
        EnsureServerExists(second);

        if (!connections[first].Add(second))
            throw new InvalidOperationException("The servers are already connected.");

        connections[second].Add(first);
    }

    public bool Disconnect(ServerId first, ServerId second)
    {
        EnsureServerExists(first);
        EnsureServerExists(second);

        var removed = connections[first].Remove(second);
        connections[second].Remove(first);
        return removed;
    }

    public bool AreConnected(ServerId first, ServerId second)
    {
        EnsureServerExists(first);
        EnsureServerExists(second);
        return connections[first].Contains(second);
    }

    public IReadOnlyCollection<Server> GetConnectedServers(ServerId serverId)
    {
        EnsureServerExists(serverId);
        return connections[serverId].Select(id => servers[id]).ToArray();
    }

    private void EnsureServerExists(ServerId serverId)
    {
        if (!servers.ContainsKey(serverId))
            throw new KeyNotFoundException($"Server '{serverId}' was not found.");
    }
}
