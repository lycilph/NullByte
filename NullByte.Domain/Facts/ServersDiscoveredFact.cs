using System.Collections.Immutable;

namespace NullByte.Domain.Facts;

/// <summary>A newly discovered server included in a network discovery occurrence.</summary>
public sealed record DiscoveredServer(Guid ServerId, string Hostname);

/// <summary>Describes the newly discovered servers revealed by one successful scan.</summary>
public sealed record ServersDiscoveredFact(ImmutableArray<DiscoveredServer> Servers) : IGameFact
{
    public string Id => GameFactIds.ServersDiscovered;

    /// <summary>Hostnames exposed to narrative templates without requiring collection traversal.</summary>
    public ImmutableArray<string> Hostnames => Servers.Select(server => server.Hostname).ToImmutableArray();
}
