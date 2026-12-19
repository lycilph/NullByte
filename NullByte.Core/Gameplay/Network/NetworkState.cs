namespace NullByte.Core.Gameplay.Network;

internal sealed class NetworkState
{
    private readonly Dictionary<string, ServerState> servers = new(StringComparer.OrdinalIgnoreCase);

    public NetworkState(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        foreach (var definition in setup.Servers)
            servers.Add(definition.Hostname, new ServerState(definition));

        foreach (var link in setup.Connections)
        {
            var from = Get(link.From);
            var to = Get(link.To);
            from.Connections.Add(to.Hostname);
            to.Connections.Add(from.Hostname);
        }
    }

    public IReadOnlyCollection<ServerState> Servers => servers.Values.ToArray();

    public ServerState? Find(string hostname) =>
        !string.IsNullOrWhiteSpace(hostname) && servers.TryGetValue(hostname.Trim(), out var server) ? server : null;

    public ServerState Get(string hostname) =>
        Find(hostname) ?? throw new KeyNotFoundException($"Server '{hostname}' was not found.");

    public bool AreConnected(string firstHostname, string secondHostname) =>
        Get(firstHostname).Connections.Contains(secondHostname);

    public IEnumerable<ServerState> GetConnectedServers(string hostname)
    {
        var server = Get(hostname);
        return server.Connections.Select(Get);
    }
}
