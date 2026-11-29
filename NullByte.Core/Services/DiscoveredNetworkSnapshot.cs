using NullByte.Core.Domain;

namespace NullByte.Core.Services;

/// <summary>
/// A read-only view of the network servers and connections currently discovered by the player.
/// </summary>
public sealed record DiscoveredNetworkSnapshot(
    IReadOnlyList<DiscoveredNetworkServer> Servers,
    IReadOnlyList<DiscoveredNetworkConnection> Connections,
    ServerId HomeServerId,
    ServerId CurrentServerId);

/// <summary>
/// A server included in a discovered network snapshot.
/// </summary>
public sealed record DiscoveredNetworkServer(
    ServerId Id,
    string Hostname,
    NetworkServerType Type);

/// <summary>
/// An undirected connection between two discovered servers.
/// </summary>
public sealed record DiscoveredNetworkConnection(
    ServerId FirstServerId,
    ServerId SecondServerId);

/// <summary>
/// The presentation-relevant category of a server in the network map.
/// </summary>
public enum NetworkServerType
{
    Standard,
    Home,
    Cloud
}
