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
    [ObservableProperty] private string ports = string.Empty;
    [ObservableProperty] private int requiredPorts;
    [ObservableProperty] private bool isSelected;

    public bool IsHomeServer => string.Equals(Hostname, "home", StringComparison.OrdinalIgnoreCase);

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
        Ports = string.Join(", ", server.Ports);
        RequiredPorts = server.RequiredPorts;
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
        HasRootAccess = HasRootAccess,
        Ports = Ports
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList(),
        RequiredPorts = RequiredPorts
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
    private bool suppressChanges;

    public ObservableCollection<NetworkNodeViewModel> Nodes { get; } = [];
    public ObservableCollection<NetworkConnectionViewModel> Connections { get; } = [];
    public PendingNetworkConnectionViewModel PendingConnection { get; }
    public ICommand DisconnectConnectorCommand { get; }
    public ICommand RemoveConnectionCommand { get; }
    public ICommand DeleteSelectedConnectionsCommand { get; }
    public IRelayCommand AddServerCommand { get; }
    public IRelayCommand RemoveServerCommand { get; }

    [ObservableProperty]
    private NetworkNodeViewModel? selectedServer;

    [ObservableProperty]
    private bool hasDefinition;

    public event EventHandler? Changed;

    public NetworkEditorViewModel()
    {
        PendingConnection = new PendingNetworkConnectionViewModel(this);
        DisconnectConnectorCommand = new RelayCommand<NetworkConnectorViewModel>(Disconnect);
        RemoveConnectionCommand = new RelayCommand<NetworkConnectionViewModel>(RemoveConnection);
        DeleteSelectedConnectionsCommand = new RelayCommand(DeleteSelectedConnections);
        AddServerCommand = new RelayCommand(AddServer, () => HasDefinition);
        RemoveServerCommand = new RelayCommand(RemoveServer, () => SelectedServer is not null && !SelectedServer.IsHomeServer);
    }

    public NetworkEditorViewModel(NetworkContentDefinition definition) : this()
    {
        LoadDefinition(definition);
    }

    public static NetworkEditorViewModel LoadDefault()
    {
        var contentRoot = Path.Combine(AppContext.BaseDirectory, "Content");
        var project = ContentProjectSerializer.Load(contentRoot);
        return new NetworkEditorViewModel(project.NetworkDefinition
            ?? throw new InvalidDataException("The content project does not define a network."));
    }

    public void Clear()
    {
        pendingSource = null;
        suppressChanges = true;
        try
        {
            foreach (var node in Nodes)
            {
                node.SelectionChanged -= OnNodeSelectionChanged;
                node.PropertyChanged -= OnNodePropertyChanged;
            }

            SelectedServer = null;
            Nodes.Clear();
            Connections.Clear();
            HasDefinition = false;
        }
        finally
        {
            suppressChanges = false;
        }

        NotifyCommandStates();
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

        suppressChanges = true;
        try
        {
            foreach (var server in definition.Servers)
            {
                var position = positions[server.Hostname];
                var location = new Point(140 + position.Layer * 320, 100 + position.Track * 190);
                var node = new NetworkNodeViewModel(server, location);
                node.SelectionChanged += OnNodeSelectionChanged;
                node.PropertyChanged += OnNodePropertyChanged;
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
        finally
        {
            suppressChanges = false;
        }

        NotifyCommandStates();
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

    internal void StartConnection(NetworkConnectorViewModel? connector) => pendingSource = connector;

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

    private void AddServer()
    {
        if (!HasDefinition)
            return;

        var hostname = CreateUniqueHostname();
        var index = Nodes.Count;
        var definition = new ServerContentDefinition
        {
            Hostname = hostname,
            MaximumMoney = 0,
            StartingMoney = 0,
            BaseDifficulty = 1,
            MinimumSecurity = 1,
            StartingSecurity = 1,
            RequiredHackingLevel = 1,
            GrowthParameter = 1,
            MaximumRam = 8,
            HasRootAccess = false
        };
        var node = new NetworkNodeViewModel(definition, new Point(140 + (index % 3) * 320, 100 + (index / 3) * 190));
        node.SelectionChanged += OnNodeSelectionChanged;
        node.PropertyChanged += OnNodePropertyChanged;
        Nodes.Add(node);
        SelectServer(node);
        NotifyChanged();
    }

    private void RemoveServer()
    {
        var node = SelectedServer;
        if (node is null || node.IsHomeServer)
            return;

        foreach (var connection in Connections.Where(connection =>
                     node.Inputs.Contains(connection.Target) || node.Outputs.Contains(connection.Source)).ToList())
        {
            Connections.Remove(connection);
        }

        node.SelectionChanged -= OnNodeSelectionChanged;
        node.PropertyChanged -= OnNodePropertyChanged;
        node.IsSelected = false;
        Nodes.Remove(node);
        SelectedServer = null;
        NotifyCommandStates();
        NotifyChanged();
    }

    private string CreateUniqueHostname()
    {
        var index = 1;
        while (Nodes.Any(node => string.Equals(node.Hostname, $"server-{index}", StringComparison.OrdinalIgnoreCase)))
            index++;

        return $"server-{index}";
    }

    private void SelectServer(NetworkNodeViewModel node)
    {
        foreach (var existing in Nodes.Where(existing => !ReferenceEquals(existing, node)))
            existing.IsSelected = false;

        node.IsSelected = true;
        SelectedServer = node;
    }

    private void OnNodeSelectionChanged(NetworkNodeViewModel node, bool isSelected)
    {
        if (isSelected)
            SelectedServer = node;
        else if (ReferenceEquals(SelectedServer, node))
            SelectedServer = null;

        NotifyCommandStates();
    }

    private void OnNodePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (suppressChanges || e.PropertyName is nameof(NetworkNodeViewModel.CurrentLocation) or nameof(NetworkNodeViewModel.IsSelected))
            return;

        NotifyChanged();
        NotifyCommandStates();
    }

    private void AddConnection(NetworkConnectorViewModel source, NetworkConnectorViewModel target)
    {
        if (Connections.Any(connection =>
                ReferenceEquals(connection.Source, source) && ReferenceEquals(connection.Target, target)))
            return;

        Connections.Add(new NetworkConnectionViewModel(source, target));
        NotifyChanged();
    }

    private void RemoveConnection(NetworkConnectionViewModel? connection)
    {
        if (connection is not null && Connections.Remove(connection))
            NotifyChanged();
    }

    private void DeleteSelectedConnections()
    {
        var removed = false;
        foreach (var connection in Connections.Where(connection => connection.IsSelected).ToList())
            removed |= Connections.Remove(connection);

        if (removed)
            NotifyChanged();
    }

    private void Disconnect(NetworkConnectorViewModel? connector)
    {
        if (connector is null)
            return;

        var removed = false;
        foreach (var connection in Connections
                     .Where(connection => ReferenceEquals(connection.Source, connector) ||
                                          ReferenceEquals(connection.Target, connector))
                     .ToList())
        {
            removed |= Connections.Remove(connection);
        }

        if (removed)
            NotifyChanged();
    }

    private void NotifyChanged()
    {
        if (!suppressChanges)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    private void NotifyCommandStates()
    {
        AddServerCommand.NotifyCanExecuteChanged();
        RemoveServerCommand.NotifyCanExecuteChanged();
    }
}
