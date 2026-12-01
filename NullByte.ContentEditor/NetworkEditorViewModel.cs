using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.World;
using System.Windows;
using System.Windows.Input;

namespace NullByte.ContentEditor;

public sealed partial class NetworkConnectorViewModel(string title) : ObservableObject
{
    [ObservableProperty]
    private Point anchor;

    [ObservableProperty]
    private bool isConnected;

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
    public NetworkConnectorViewModel Input { get; } = new("In");
    public NetworkConnectorViewModel Output { get; } = new("Out");
}

public sealed class NetworkConnectionViewModel(NetworkConnectorViewModel source, NetworkConnectorViewModel target)
{
    public NetworkConnectorViewModel Source { get; } = source;
    public NetworkConnectorViewModel Target { get; } = target;

    public void SetConnected(bool connected)
    {
        Source.IsConnected = connected;
        Target.IsConnected = connected;
    }
}

public sealed class PendingNetworkConnectionViewModel(NetworkEditorViewModel editor)
{
    private NetworkConnectorViewModel? source;

    public ICommand StartedCommand { get; } =
        new RelayCommand<NetworkConnectorViewModel>(connector => editor.StartConnection(connector));

    public ICommand CompletedCommand { get; } =
        new RelayCommand<NetworkConnectorViewModel>(connector => editor.CompleteConnection(connector));
}

public sealed partial class NetworkEditorViewModel : ObservableObject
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

    public NetworkEditorViewModel(NetworkDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        PendingConnection = new PendingNetworkConnectionViewModel(this);
        DisconnectConnectorCommand = new RelayCommand<NetworkConnectorViewModel>(Disconnect);

        var count = definition.Servers.Count;
        for (var index = 0; index < count; index++)
        {
            var angle = 2 * Math.PI * index / count;
            var location = new Point(500 + Math.Cos(angle) * 420, 350 + Math.Sin(angle) * 260);
            Nodes.Add(new NetworkNodeViewModel(definition.Servers[index], location));
        }

        var nodesByHostname = Nodes.ToDictionary(node => node.Hostname, StringComparer.OrdinalIgnoreCase);
        foreach (var connection in definition.Connections)
        {
            if (nodesByHostname.TryGetValue(connection.From, out var from) &&
                nodesByHostname.TryGetValue(connection.To, out var to))
            {
                AddConnection(from.Output, to.Input);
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
            !Nodes.Any(node => ReferenceEquals(node.Output, pendingSource)) ||
            !Nodes.Any(node => ReferenceEquals(node.Input, target)))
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

        var connection = new NetworkConnectionViewModel(source, target);
        connection.SetConnected(true);
        Connections.Add(connection);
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
            connection.SetConnected(Connections.Any(existing =>
                ReferenceEquals(existing.Source, connection.Source) ||
                ReferenceEquals(existing.Target, connection.Source)));
            connection.SetConnected(Connections.Any(existing =>
                ReferenceEquals(existing.Source, connection.Target) ||
                ReferenceEquals(existing.Target, connection.Target)));
        }
    }
}
