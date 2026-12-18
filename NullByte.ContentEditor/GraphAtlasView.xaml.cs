using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace NullByte.ContentEditor;

public partial class GraphAtlasView : UserControl, INotifyPropertyChanged
{
    public ObservableCollection<GraphNode> Nodes { get; } = [];
    public ObservableCollection<GraphConnection> Connections { get; } = [];

    private GraphNode? selectedNode;

    public GraphNode? SelectedNode
    {
        get => selectedNode;
        private set
        {
            if (ReferenceEquals(selectedNode, value)) return;
            if (selectedNode is not null) selectedNode.IsSelected = false;
            selectedNode = value;
            if (selectedNode is not null) selectedNode.IsSelected = true;
            OnPropertyChanged();
        }
    }

    public GraphAtlasView()
    {
        InitializeComponent();
        DataContext = this;
        BuildGraph();
    }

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

    private void Node_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: GraphNode node })
            SelectedNode = node;
    }

    private void Layer_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;

        var enabledLayers = new HashSet<string>(StringComparer.Ordinal);
        if (NetworkLayerCheck.IsChecked == true) enabledLayers.Add("Network");
        if (ProgressionLayerCheck.IsChecked == true) enabledLayers.Add("Progression");
        if (NarrativeLayerCheck.IsChecked == true) enabledLayers.Add("Narrative");

        foreach (var node in Nodes)
            node.IsLayerVisible = enabledLayers.Contains(node.Layer);
        foreach (var connection in Connections)
            connection.IsLayerVisible = enabledLayers.Contains(connection.Layer);
    }

    private void Editor_Loaded(object sender, RoutedEventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => Editor.FitToScreen());
    }

    private void Fit_Click(object sender, RoutedEventArgs e) => Editor.FitToScreen();

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => Editor.ZoomIn();

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => Editor.ZoomOut();

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class GraphNode : INotifyPropertyChanged
{
    private bool isSelected;
    private bool isLayerVisible = true;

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

    public bool IsSelected
    {
        get => isSelected;
        set => SetField(ref isSelected, value);
    }

    public bool IsLayerVisible
    {
        get => isLayerVisible;
        set => SetField(ref isLayerVisible, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class GraphConnector : INotifyPropertyChanged
{
    private Point anchor;

    public Point Anchor
    {
        get => anchor;
        set
        {
            if (anchor == value) return;
            anchor = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Anchor)));
        }
    }

    public bool IsConnected => true;

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class GraphConnection : INotifyPropertyChanged
{
    private bool isLayerVisible = true;

    public GraphConnection(GraphConnector source, GraphConnector target, string layer)
    {
        Source = source;
        Target = target;
        Layer = layer;
    }

    public GraphConnector Source { get; }
    public GraphConnector Target { get; }
    public string Layer { get; }

    public bool IsLayerVisible
    {
        get => isLayerVisible;
        set
        {
            if (isLayerVisible == value) return;
            isLayerVisible = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLayerVisible)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
