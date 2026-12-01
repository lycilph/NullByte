using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content;
using NullByte.Core.Graph;
using NullByte.Core.World;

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

public sealed partial class NetworkNodeViewModel : ObservableObject
{
    [ObservableProperty] private Point currentLocation;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHomeServer))]
    private string hostname = string.Empty;
    [ObservableProperty] private double maximumMoney;
    [ObservableProperty] private double startingMoney;
    [ObservableProperty] private double baseDifficulty;
    [ObservableProperty] private double minimumSecurity;
    [ObservableProperty] private double startingSecurity;
    [ObservableProperty] private int requiredHackingLevel;
    [ObservableProperty] private double growthParameter;
    [ObservableProperty] private double maximumRam;
    [ObservableProperty] private bool hasRootAccess;
    [ObservableProperty] private bool isSelected;

    public bool IsHomeServer => string.Equals(Hostname, "home", StringComparison.OrdinalIgnoreCase);

    // Nodify's ItemContainer.IsSelected is bound directly to this property.
    // This is the selection signal used by the properties panel.
    internal event Action<NetworkNodeViewModel, bool>? SelectionChanged;

    public ObservableCollection<NetworkConnectorViewModel> Inputs { get; } = [new("In")];
    public ObservableCollection<NetworkConnectorViewModel> Outputs { get; } = [new("Out")];

    public NetworkNodeViewModel(ServerContentDefinition server, Point location)
    {
        CurrentLocation = location;
        Hostname = server.Hostname;
        MaximumMoney = server.MaximumMoney;
        StartingMoney = server.StartingMoney;
        BaseDifficulty = server.BaseDifficulty;
        MinimumSecurity = server.MinimumSecurity;
        StartingSecurity = server.StartingSecurity;
        RequiredHackingLevel = server.RequiredHackingLevel;
        GrowthParameter = server.GrowthParameter;
        MaximumRam = server.MaximumRam;
        HasRootAccess = server.HasRootAccess;
    }

    partial void OnIsSelectedChanged(bool value) => SelectionChanged?.Invoke(this, value);

    public ServerContentDefinition ToDefinition() => new()
    {
        Hostname = Hostname,
        MaximumMoney = MaximumMoney,
        StartingMoney = StartingMoney,
        BaseDifficulty = BaseDifficulty,
        MinimumSecurity = MinimumSecurity,
        StartingSecurity = StartingSecurity,
        RequiredHackingLevel = RequiredHackingLevel,
        GrowthParameter = GrowthParameter,
        MaximumRam = MaximumRam,
        HasRootAccess = HasRootAccess
    };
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

public sealed partial class NetworkEditorViewModel : ObservableObject
{
    private NetworkConnectorViewModel? pendingSource;

    public ObservableCollection<NetworkNodeViewModel> Nodes { get; } = [];
    public ObservableCollection<NetworkConnectionViewModel> Connections { get; } = [];
    public PendingNetworkConnectionViewModel PendingConnection { get; }
    public ICommand DisconnectConnectorCommand { get; }
    public ICommand RemoveConnectionCommand { get; }
    public ICommand DeleteSelectedConnectionsCommand { get; }

    [ObservableProperty]
    private NetworkNodeViewModel? selectedServer;

    [ObservableProperty]
    private bool hasDefinition;

    public NetworkEditorViewModel()
    {
        PendingConnection = new PendingNetworkConnectionViewModel(this);
        DisconnectConnectorCommand = new RelayCommand<NetworkConnectorViewModel>(Disconnect);
        RemoveConnectionCommand = new RelayCommand<NetworkConnectionViewModel>(RemoveConnection);
        DeleteSelectedConnectionsCommand = new RelayCommand(DeleteSelectedConnections);
    }

    public NetworkEditorViewModel(NetworkContentDefinition definition) : this()
    {
        LoadDefinition(definition);
    }

    // Kept as an explicit helper for tests and tooling. The editor itself must
    // only populate the graph from the project selected by the user.
    public static NetworkEditorViewModel LoadDefault()
    {
        var contentRoot = Path.Combine(AppContext.BaseDirectory, "Content");
        var project = ContentProjectSerializer.Load(contentRoot);
        return new NetworkEditorViewModel(project.NetworkDefinition
            ?? throw new InvalidDataException("The content project does not define a network."));
    }

    public void Clear()
    {
        foreach (var node in Nodes)
            node.SelectionChanged -= OnNodeSelectionChanged;

        SelectedServer = null;
        Nodes.Clear();
        Connections.Clear();
        HasDefinition = false;
    }

    public void LoadDefinition(NetworkContentDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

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

        Clear();

        foreach (var server in definition.Servers)
        {
            var position = positions[server.Hostname];
            var location = new Point(140 + position.Layer * 320, 100 + position.Track * 190);
            var node = new NetworkNodeViewModel(server, location);
            node.SelectionChanged += OnNodeSelectionChanged;
            Nodes.Add(node);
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

        HasDefinition = true;
    }

    public void Validate()
    {
        if (!HasDefinition)
            throw new InvalidOperationException("Open a content project with a network definition before validating the server network.");

        var runtimeDefinition = NetworkContentFactory.ToRuntimeDefinition(ToDefinition());
        _ = new NetworkLoader().Load(runtimeDefinition);
    }

    public NetworkContentDefinition ToDefinition() => new()
    {
        Servers = Nodes.Select(node => node.ToDefinition()).ToList(),
        Connections = Connections.Select(connection => new ConnectionContentDefinition
        {
            From = Nodes.First(node => node.Outputs.Contains(connection.Source)).Hostname,
            To = Nodes.First(node => node.Inputs.Contains(connection.Target)).Hostname
        }).ToList()
    };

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

    private void OnNodeSelectionChanged(NetworkNodeViewModel node, bool isSelected)
    {
        if (isSelected)
            SelectedServer = node;
        else if (ReferenceEquals(SelectedServer, node))
            SelectedServer = null;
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
