namespace NullByte.Domain.Networking;

public sealed class Network
{
    private readonly Dictionary<ServerId, Server> _servers = [];
    private readonly Dictionary<string, ServerId> _serverIdsByHostname = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<ServerId, HashSet<ServerId>> _connections = [];

    public IReadOnlyCollection<Server> Servers => _servers.Values.ToArray();

    public void AddServer(Server server)
    {
        ArgumentNullException.ThrowIfNull(server);

        if (_servers.ContainsKey(server.Id))
            throw new InvalidOperationException($"A server with ID '{server.Id}' already exists.");

        if (_serverIdsByHostname.ContainsKey(server.Hostname))
            throw new InvalidOperationException($"A server with hostname '{server.Hostname}' already exists.");

        _servers.Add(server.Id, server);
        _serverIdsByHostname.Add(server.Hostname, server.Id);
        _connections.Add(server.Id, []);
    }

    public bool Contains(ServerId serverId) => _servers.ContainsKey(serverId);

    public Server GetServer(ServerId serverId) =>
        _servers.TryGetValue(serverId, out var server)
            ? server
            : throw new KeyNotFoundException($"Server '{serverId}' was not found.");

    public Server? FindByHostname(string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);

        return _serverIdsByHostname.TryGetValue(hostname.Trim(), out var serverId)
            ? _servers[serverId]
            : null;
    }

    public void RenameServer(ServerId serverId, string hostname)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var normalizedHostname = hostname.Trim();

        if (_serverIdsByHostname.TryGetValue(normalizedHostname, out var existingId) && existingId != serverId)
            throw new InvalidOperationException($"A server with hostname '{normalizedHostname}' already exists.");

        var server = GetServer(serverId);
        _serverIdsByHostname.Remove(server.Hostname);
        server.Rename(normalizedHostname);
        _serverIdsByHostname.Add(server.Hostname, serverId);
    }

    public void Connect(ServerId first, ServerId second)
    {
        if (first == second)
            throw new ArgumentException("A server cannot connect to itself.", nameof(second));

        EnsureServerExists(first);
        EnsureServerExists(second);

        if (!_connections[first].Add(second))
            throw new InvalidOperationException("The servers are already connected.");

        _connections[second].Add(first);
    }

    public bool Disconnect(ServerId first, ServerId second)
    {
        EnsureServerExists(first);
        EnsureServerExists(second);

        var removed = _connections[first].Remove(second);
        _connections[second].Remove(first);
        return removed;
    }

    public IReadOnlyCollection<Server> GetConnectedServers(ServerId serverId)
    {
        EnsureServerExists(serverId);
        return _connections[serverId].Select(id => _servers[id]).ToArray();
    }

    private void EnsureServerExists(ServerId serverId)
    {
        if (!_servers.ContainsKey(serverId))
            throw new KeyNotFoundException($"Server '{serverId}' was not found.");
    }
}
