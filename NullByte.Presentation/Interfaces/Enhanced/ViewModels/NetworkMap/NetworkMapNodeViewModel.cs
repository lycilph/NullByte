using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;

/// <summary>
/// One discovered server in the map. Instances are recreated on each load; the
/// selection is re-resolved by <see cref="ServerId"/>.
/// </summary>
public partial class NetworkMapNodeViewModel : ObservableObject
{
    private const double NodeWidthValue = 190;
    private const double NodeHeightValue = 78;

    public NetworkMapNodeViewModel(
        ServerId serverId,
        string hostname,
        double x,
        double y,
        bool isCurrent,
        bool isHome,
        bool hasRootAccess,
        bool hasBackdoor,
        int openedPortCount,
        int requiredPortCount,
        int? hopsFromCurrent,
        bool canConnect = false)
    {
        ServerId = serverId;
        Hostname = hostname;
        X = x;
        Y = y;
        IsCurrent = isCurrent;
        IsHome = isHome;
        HasRootAccess = hasRootAccess;
        HasBackdoor = hasBackdoor;
        OpenedPortCount = openedPortCount;
        RequiredPortCount = requiredPortCount;
        HopsFromCurrent = hopsFromCurrent;
        CanConnect = canConnect;

        PortPips = [.. Enumerable.Range(0, requiredPortCount).Select(index => index < openedPortCount)];
        PortsDisplay = requiredPortCount == 0 ? "—" : $"{openedPortCount}/{requiredPortCount}";
        PipsText = requiredPortCount == 0
            ? string.Empty
            : string.Concat(Enumerable.Repeat("●", Math.Min(openedPortCount, requiredPortCount))
                .Concat(Enumerable.Repeat("○", Math.Max(0, requiredPortCount - openedPortCount))));
        HopsDisplay = hopsFromCurrent?.ToString() ?? "—";
        AutomationName =
            $"{hostname}{(isCurrent ? ", current server" : string.Empty)}{(isHome ? ", home server" : string.Empty)}, " +
            $"{(hasRootAccess ? "root access" : "no root")}, " +
            $"{(hasBackdoor ? "backdoor" : "no backdoor")}, " +
            $"{openedPortCount} of {requiredPortCount} ports, " +
            (hopsFromCurrent is { } hops
                ? $"{hops} {(hops == 1 ? "hop" : "hops")} from current server"
                : "no route from current server");
    }

    public ServerId ServerId { get; }

    public string Hostname { get; }

    public double X { get; }

    public double Y { get; }

    public bool IsCurrent { get; }

    /// <summary>True only for the authored home server, when it has been discovered.</summary>
    public bool IsHome { get; }

    public bool HasRootAccess { get; }

    public bool HasBackdoor { get; }

    public int OpenedPortCount { get; }

    public int RequiredPortCount { get; }

    /// <summary>Hops from the current server over discovered links; null when unreachable.</summary>
    public int? HopsFromCurrent { get; }

    /// <summary>Core's answer to whether a Connect to this server would be accepted right now.</summary>
    public bool CanConnect { get; }

    /// <summary>BFS layer from home; -1 when the server is unreachable from home (tray).</summary>
    public int LayerIndex { get; init; } = -1;

    public bool IsInTray => LayerIndex < 0;

    public NetworkMapPoint LocationPoint => new(X, Y);

    public double NodeWidth => NodeWidthValue;

    public double NodeHeight => NodeHeightValue;

    /// <summary>Left-edge anchor for incoming bezier edges (invisible in the node template).</summary>
    public NetworkMapConnectorViewModel InputConnector { get; } = new();

    /// <summary>Right-edge anchor for outgoing bezier edges (invisible in the node template).</summary>
    public NetworkMapConnectorViewModel OutputConnector { get; } = new();

    public IReadOnlyList<NetworkMapNodeViewModel> Neighbours { get; set; } = [];

    /// <summary>Shortest path current to this server (inclusive); empty when unreachable.</summary>
    public IReadOnlyList<NetworkMapNodeViewModel> PathFromCurrent { get; set; } = [];

    public IReadOnlyList<bool> PortPips { get; }

    /// <summary>Ports-ready only when at least one port is required and all are open; 0/0 is never ready.</summary>
    public bool IsPortsReady => RequiredPortCount > 0 && OpenedPortCount >= RequiredPortCount;

    public string PortsDisplay { get; }

    public string PipsText { get; }

    public string HopsDisplay { get; }

    public string HopsText => HopsFromCurrent is null
        ? "no route"
        : HopsFromCurrent == 0
            ? "you are here"
            : HopsFromCurrent == 1
                ? "1 hop"
                : $"{HopsFromCurrent} hops";

    public string AutomationName { get; }

    public string StatusText =>
        (IsCurrent ? "current · " : string.Empty) +
        (HasRootAccess ? "root" : "no root") + " · " +
        (HasBackdoor ? "backdoor" : "no backdoor");

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsDimmed { get; set; }

    /// <summary>True for servers first seen on the latest refresh, until selected or refreshed again.</summary>
    [ObservableProperty]
    public partial bool IsNew { get; set; }
}

/// <summary>One dot in the inspector mini-map, positioned in mini-map coordinates.</summary>
public sealed class NetworkMapMiniMapNodeViewModel
{
    public required NetworkMapNodeViewModel Source { get; init; }

    public required double DotLeft { get; init; }

    public required double DotTop { get; init; }
}

/// <summary>One scaled edge in the inspector mini-map.</summary>
public sealed class NetworkMapMiniMapEdgeViewModel
{
    public required NetworkMapConnectionViewModel Connection { get; init; }

    public required double X1 { get; init; }

    public required double Y1 { get; init; }

    public required double X2 { get; init; }

    public required double Y2 { get; init; }
}

/// <summary>Anchor holder for one node edge point; the connector element reports its centre here.</summary>
public partial class NetworkMapConnectorViewModel : ObservableObject
{
    [ObservableProperty]
    public partial NetworkMapPoint Anchor { get; set; }

    public bool IsConnected => true;
}

public partial class NetworkMapConnectionViewModel : ObservableObject
{
    public required ServerId FromId { get; init; }

    public required ServerId ToId { get; init; }

    public required NetworkMapConnectorViewModel Source { get; init; }

    public required NetworkMapConnectorViewModel Target { get; init; }

    /// <summary>True when this link lies on the shortest path from the current server to the selection.</summary>
    [ObservableProperty]
    public partial bool IsPath { get; set; }

    [ObservableProperty]
    public partial bool IsDimmed { get; set; }
}

/// <summary>Dashed tray outline in graph coordinates; hidden when every server is reachable from home.</summary>
public partial class NetworkMapTrayDecoratorViewModel : ObservableObject
{
    [ObservableProperty]
    public partial NetworkMapPoint Location { get; set; }

    [ObservableProperty]
    public partial double Width { get; set; }

    [ObservableProperty]
    public partial double Height { get; set; }

    [ObservableProperty]
    public partial bool IsVisible { get; set; }
}
