using System.Collections.Immutable;
using NullByte.Core.Contracts;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Network;

public sealed record ScanCommand : ICommand<ScanResult>;

public sealed record ScanResult(
    string CurrentServer,
    ImmutableArray<string> Neighbors,
    ImmutableArray<string> NewlyDiscovered);

public sealed record ConnectCommand(string Hostname) : ICommand<string>;

public sealed record HomeCommand : ICommand<string>;

public sealed record GetNetworkOverviewQuery : IQuery<NetworkOverviewView>;

public sealed record GetServerDetailsQuery(string Hostname) : IQuery<ServerDetailsView?>;

public sealed record ServersDiscovered(ImmutableArray<string> Servers) : GameEvent;

public sealed record ServerConnected(string Hostname, string PreviousHostname) : GameEvent;
