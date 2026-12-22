using NullByte.Core.Persistence;
using System.Collections.Immutable;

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

    internal static void ValidateSnapshot(
        ImmutableArray<SnapshotServer> snapshot,
        SnapshotValidationContext context)
    {
        if (snapshot.IsDefault)
            throw new ArgumentException("Save snapshot is missing server state.");

        var definitions = context.ServerDefinitions;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var server in snapshot)
        {
            if (server is null)
                throw new ArgumentException("Save snapshot contains a null server entry.");
            if (!context.TryGetServerDefinition(server.Hostname, out var definition))
                throw new ArgumentException($"Save snapshot references unknown server '{server.Hostname}'.");
            if (!seen.Add(server.Hostname))
                throw new ArgumentException($"Save snapshot contains duplicate server '{server.Hostname}'.");
            if (server.Money < 0m || server.Money > definition.MaximumMoney)
                throw new ArgumentException($"Saved money for server '{server.Hostname}' is out of range.");
            if (!double.IsFinite(server.Security) ||
                server.Security < definition.MinimumSecurity ||
                server.Security > 100d)
            {
                throw new ArgumentException($"Saved security for server '{server.Hostname}' is out of range.");
            }
        }

        if (seen.Count != definitions.Count)
            throw new ArgumentException("Save snapshot is missing state for one or more servers.");
    }

    public ImmutableArray<SnapshotServer> Capture() =>
        servers.Values
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => new SnapshotServer(server.Hostname, server.Money, server.Security))
            .ToImmutableArray();

    public void Restore(ImmutableArray<SnapshotServer> snapshot)
    {
        foreach (var saved in snapshot)
            Get(saved.Hostname).Restore(saved.Money, saved.Security);
    }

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
