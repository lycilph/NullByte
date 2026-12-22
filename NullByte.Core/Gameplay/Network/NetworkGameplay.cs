using NullByte.Core.Contracts;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

public sealed record ScanCommand : ICommand<ScanResult>;

public sealed record ScanResult(
    string CurrentServer,
    ImmutableArray<string> Neighbors,
    ImmutableArray<string> NewlyDiscovered);

public sealed record ConnectCommand(string Hostname) : ICommand<string>;

public sealed record HomeCommand : ICommand<string>;

public sealed record NukeCommand : ICommand<NukeResult>;

public sealed record NukeResult(string Hostname);

public sealed record OpenServerPortCommand(ServerPort Port) : ICommand<OpenServerPortResult>;

public sealed record OpenServerPortResult(
    string Hostname,
    ServerPort Port,
    int OpenedPorts,
    int RequiredPorts);

public sealed record GetNetworkOverviewQuery : IQuery<NetworkOverviewView>;

public sealed record GetServerDetailsQuery(string Hostname) : IQuery<ServerDetailsView?>;

public sealed record ServersDiscovered(ImmutableArray<string> Servers) : GameEvent;

public sealed record ServerConnected(string Hostname, string PreviousHostname) : GameEvent;

public sealed record ServerPortOpened(
    string Hostname,
    ServerPort Port,
    int OpenedPorts,
    int RequiredPorts) : GameEvent;

public sealed record RootAccessGranted(string Hostname) : GameEvent;
