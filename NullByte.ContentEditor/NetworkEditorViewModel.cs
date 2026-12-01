using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.World;
using NullByte.Core.Graph;
using System.Windows;
using System.Windows.Input;

namespace NullByte.ContentEditor;

public sealed partial class NetworkConnectorViewModel(string title) : ObservableObject
{
    [ObservableProperty]
    private Point anchor;

    // Nodify uses this flag to keep the connector anchor updated, including
    // while the connector has no network links.
    [ObservableProperty]
    private bool isConnected = true;

    public string Title { get; } = title;
}

public sealed partial class NetworkNodeViewModel(ServerDefinition server, Point location) : ObservableObject
{
    [ObservableProperty]
    private Point currentLocation = location;

    public string Hostname { get; } = server.Hostname;
    public double MaximumMoney { get; } = server.MaximumMoney;
    public double MaximumRam { get; } = server.MaximumRam;
    public int RequiredHackingLevel { get; } = server.RequiredHackingLevel;
    public ObservableCollection<NetworkConnectorViewModel> Inputs { get; } = [new("In")];
    public ObservableCollection<NetworkConnectorViewModel> Outputs { get; } = [new("Out")];
}

public sealed partial class NetworkConnectionViewModel(
    NetworkConnectorViewModel source,
    NetworkConnectorViewModel target) : ObservableObject
{
    [ObservableProperty]
    private bool isSelected;

    public NetworkConnectorViewModel Source { get; } = source;
    public NetworkConnectorViewModel Target { get; } = target;
}

public sealed class PendingNetworkConnectionViewModel(NetworkEditorViewModel editor)
{
    public ICommand StartedCommand { get; } =
        new RelayCommand<NetworkConnectorViewModel>(connector => editor.StartConnection(connector));

    public ICommand CompletedCommand { get; } =
        new RelayCommand<NetworkConnectorViewModel>(connector => editor.CompleteConnection(connector));
}

public sealed class NetworkEditorViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private NetworkConnectorViewModel? pendingSource;

    public ObservableCollection<NetworkNodeViewModel> Nodes { get; } = [];
    public ObservableCollection<NetworkConnectionViewModel> Connections { get; } = [];
    public PendingNetworkConnectionViewModel PendingConnection { get; }
    public ICommand DisconnectConnectorCommand { get; }
    public ICommand RemoveConnectionCommand { get; }
    public ICommand DeleteSelectedConnectionsCommand { get; }

    public NetworkEditorViewModel(NetworkDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        PendingConnection = new PendingNetworkConnectionViewModel(this);
        DisconnectConnectorCommand = new RelayCommand<NetworkConnectorViewModel>(Disconnect);
        RemoveConnectionCommand = new RelayCommand<NetworkConnectionViewModel>(RemoveConnection);
        DeleteSelectedConnectionsCommand = new RelayCommand(DeleteSelectedConnections);

        var rootServer = definition.Servers.FirstOrDefault(server =>
            string.Equals(server.Hostname, "home", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("The network definition must contain the home server.");
        var graphLayout = NetworkGraphLayout.Create(
            definition.Servers.Select(server =>
                new NetworkGraphNode(server.Hostname, server.Hostname)).ToArray(),
            definition.Connections.Select(connection =>
                new NetworkGraphConnection(connection.From, connection.To)).ToArray(),
            rootServer.Hostname);
        var positions = graphLayout.Nodes.ToDictionary(
            position => position.NodeId, StringComparer.OrdinalIgnoreCase);

        foreach (var server in definition.Servers)
        {
            var position = positions[server.Hostname];
            var location = new Point(140 + position.Layer * 320, 100 + position.Track * 190);
            Nodes.Add(new NetworkNodeViewModel(server, location));
        }

        var nodesByHostname = Nodes.ToDictionary(node => node.Hostname, StringComparer.OrdinalIgnoreCase);
        foreach (var connection in definition.Connections)
        {
            if (nodesByHostname.TryGetValue(connection.From, out var from) &&
                nodesByHostname.TryGetValue(connection.To, out var to))
            {
                AddConnection(from.Outputs[0], to.Inputs[0]);
            }
        }
    }

    public static NetworkEditorViewModel LoadDefault()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Data", "initial-network.json");
        var json = File.ReadAllText(path);
        var definition = JsonSerializer.Deserialize<NetworkDefinition>(json, JsonOptions)
            ?? throw new InvalidDataException("The initial network file did not contain a network definition.");

        return new NetworkEditorViewModel(definition);
    }

    internal void StartConnection(NetworkConnectorViewModel? connector)
    {
        pendingSource = connector;
    }

    internal void CompleteConnection(NetworkConnectorViewModel? target)
    {
        if (pendingSource is null || target is null)
            return;

        if (ReferenceEquals(pendingSource, target) ||
            !Nodes.Any(node => node.Outputs.Contains(pendingSource)) ||
            !Nodes.Any(node => node.Inputs.Contains(target)))
        {
            pendingSource = null;
            return;
        }

        AddConnection(pendingSource, target);
        pendingSource = null;
    }

    private void AddConnection(NetworkConnectorViewModel source, NetworkConnectorViewModel target)
    {
        if (Connections.Any(connection =>
                ReferenceEquals(connection.Source, source) && ReferenceEquals(connection.Target, target)))
            return;

        Connections.Add(new NetworkConnectionViewModel(source, target));
    }

    private void RemoveConnection(NetworkConnectionViewModel? connection)
    {
        if (connection is not null)
            Connections.Remove(connection);
    }

    private void DeleteSelectedConnections()
    {
        foreach (var connection in Connections.Where(connection => connection.IsSelected).ToList())
            Connections.Remove(connection);
    }

    private void Disconnect(NetworkConnectorViewModel? connector)
    {
        if (connector is null)
            return;

        foreach (var connection in Connections
                     .Where(connection => ReferenceEquals(connection.Source, connector) ||
                                          ReferenceEquals(connection.Target, connector))
                     .ToList())
        {
            Connections.Remove(connection);
        }
    }
}
