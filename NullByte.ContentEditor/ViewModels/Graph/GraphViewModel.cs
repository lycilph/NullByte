using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;
using System.Windows;

namespace NullByte.ContentEditor.ViewModels.Graph;

public partial class GraphViewModel : ObservableObject
{
    public ObservableCollection<GraphNode> Nodes { get; } = [];
    public ObservableCollection<GraphConnection> Connections { get; } = [];

    [ObservableProperty]
    private GraphNode? selectedNode;

    [ObservableProperty]
    private bool isNetworkLayerVisible = true;

    [ObservableProperty]
    private bool isProgressionLayerVisible = true;

    [ObservableProperty]
    private bool isNarrativeLayerVisible = true;

    public GraphViewModel() => BuildGraph();

    partial void OnSelectedNodeChanging(GraphNode? value)
    {
        if (selectedNode is not null)
            selectedNode.IsSelected = false;
    }

    partial void OnSelectedNodeChanged(GraphNode? value)
    {
        if (value is not null)
            value.IsSelected = true;
    }

    partial void OnIsNetworkLayerVisibleChanged(bool value) => UpdateLayerVisibility();
    partial void OnIsProgressionLayerVisibleChanged(bool value) => UpdateLayerVisibility();
    partial void OnIsNarrativeLayerVisibleChanged(bool value) => UpdateLayerVisibility();

    [RelayCommand]
    private void SelectNode(GraphNode node) => SelectedNode = node;

    private void UpdateLayerVisibility()
    {
        foreach (var node in Nodes)
            node.IsLayerVisible = IsLayerVisible(node.Layer);
        foreach (var connection in Connections)
            connection.IsLayerVisible = IsLayerVisible(connection.Layer);
    }

    private bool IsLayerVisible(string layer) => layer switch
    {
        "Network" => IsNetworkLayerVisible,
        "Progression" => IsProgressionLayerVisible,
        "Narrative" => IsNarrativeLayerVisible,
        _ => false
    };

    private void BuildGraph()
    {
        var home = AddNode("home", "HOME", "root · 0 GB", new Point(50, 70),
            "Network", "network.json", "Starting point for the player's network.", "✓ Valid");
        var noodles = AddNode("n00dles", "N00DLES", "money · 4 GB", new Point(310, 70),
            "Network", "network.json", "Early-game target reachable from home.", "✓ Valid");
        var harbor = AddNode("harbor", "HARBOR", "sql · ssh · 16 GB", new Point(570, 70),
            "Network", "network.json", "Mid-game server with SQL and SSH ports.", "✓ Valid");
        var tidelane = AddNode("tidelane-exchange", "TIDELANE", "NEW · draft · 16 GB", new Point(830, 70),
            "Network", "network.json", "New server draft connected from harbor.", "● Draft · awaiting validation");
        var firstHack = AddNode("tutorial.network.first-hack", "FIRST HACK", "milestone", new Point(310, 270),
            "Progression", "progression.json", "Triggered by a successful server hack.", "✓ Valid");
        var narrative = AddNode("system.tidelane-first-hack", "FIRST EXTERNAL ACTION", "event · placeholder error", new Point(650, 270),
            "Narrative", "narrative/events.json", "Narrative event for the first successful Tidelane hack.", "✕ Unknown placeholder {host}");

        Connections.Add(new GraphConnection(home.OutputConnector, noodles.InputConnector, "Network"));
        Connections.Add(new GraphConnection(noodles.OutputConnector, harbor.InputConnector, "Network"));
        Connections.Add(new GraphConnection(harbor.OutputConnector, tidelane.InputConnector, "Network"));
        Connections.Add(new GraphConnection(noodles.OutputConnector, firstHack.InputConnector, "Progression"));
        Connections.Add(new GraphConnection(firstHack.OutputConnector, narrative.InputConnector, "Narrative"));
        Connections.Add(new GraphConnection(harbor.OutputConnector, narrative.InputConnector, "Narrative"));

        SelectedNode = narrative;
    }

    private GraphNode AddNode(string id, string title, string subtitle, Point location,
        string layer, string file, string description, string validation)
    {
        var node = new GraphNode(id, title, subtitle, location, layer, file, description, validation);
        Nodes.Add(node);
        return node;
    }
}

public partial class GraphNode : ObservableObject
{
    public GraphNode(string id, string title, string subtitle, Point location,
        string layer, string file, string description, string validation)
    {
        Id = id;
        Title = title;
        Subtitle = subtitle;
        Location = location;
        Layer = layer;
        File = file;
        Description = description;
        Validation = validation;
    }

    public string Id { get; }
    public string Title { get; }
    public string Subtitle { get; }
    public Point Location { get; }
    public string Layer { get; }
    public string File { get; }
    public string Description { get; }
    public string Validation { get; }
    public GraphConnector InputConnector { get; } = new();
    public GraphConnector OutputConnector { get; } = new();

    [ObservableProperty]
    private bool isSelected;

    [ObservableProperty]
    private bool isLayerVisible = true;
}

public partial class GraphConnector : ObservableObject
{
    [ObservableProperty]
    private Point anchor;

    public bool IsConnected => true;
}

public partial class GraphConnection : ObservableObject
{
    public GraphConnection(GraphConnector source, GraphConnector target, string layer)
    {
        Source = source;
        Target = target;
        Layer = layer;
    }

    public GraphConnector Source { get; }
    public GraphConnector Target { get; }
    public string Layer { get; }

    [ObservableProperty]
    private bool isLayerVisible = true;
}
