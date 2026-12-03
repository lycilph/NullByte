using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Content;
using NullByte.Core.Narrative;
using NullByte.Core.Graph;

namespace NullByte.ContentEditor;

public sealed partial class ProgressionConnectorViewModel(string title) : ObservableObject
{
    [ObservableProperty] private Point anchor;
    [ObservableProperty] private bool isConnected = true;
    public string Title { get; } = title;
}

public sealed partial class ProgressionNodeViewModel : ObservableObject
{
    [ObservableProperty] private string name = string.Empty;
    [ObservableProperty] private string description = string.Empty;
    [ObservableProperty] private string gameplayEventId = string.Empty;
    [ObservableProperty] private string narrativeEntryId = string.Empty;
    [ObservableProperty] private int sortOrder;
    [ObservableProperty] private double price;
    [ObservableProperty] private string narrativeText = string.Empty;
    [ObservableProperty] private string narrativeAct = string.Empty;
    [ObservableProperty] private string narrativeMilestoneId = string.Empty;
    [ObservableProperty] private Point currentLocation;
    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private bool isConnectedToSelected;

    public string Id { get; private set; }
    public ProgressionNodeType Type { get; }
    public string TypeLabel => Type == ProgressionNodeType.NarrativeEvent ? "Narrative event" : Type.ToString();
    public string Header => $"{TypeLabel}: {Name}";
    public string NodeDescription => Type == ProgressionNodeType.NarrativeEvent ? string.Empty : Description;
    public bool IsAuthoredReadOnly => Type == ProgressionNodeType.NarrativeEvent;
    public Brush NodeBackground => Type == ProgressionNodeType.NarrativeEvent
        ? new SolidColorBrush(Color.FromRgb(91, 61, 125))
        : new SolidColorBrush(Color.FromRgb(45, 55, 68));
    public ObservableCollection<ProgressionConnectorViewModel> Inputs { get; } = [new("In")];
    public ObservableCollection<ProgressionConnectorViewModel> Outputs { get; } = [new("Out")];
    internal event Action<ProgressionNodeViewModel, bool>? SelectionChanged;

    public ProgressionNodeViewModel(ProgressionCapabilityDefinition item, Point location)
    {
        Id = item.Id; Type = ProgressionNodeType.Capability; CurrentLocation = location;
        Name = item.Name; Description = item.Description;
    }

    public ProgressionNodeViewModel(ProgressionMilestoneDefinition item, Point location)
    {
        Id = item.Id; Type = ProgressionNodeType.Milestone; CurrentLocation = location;
        Name = item.Name; Description = item.Description; GameplayEventId = item.GameplayEventId;
        NarrativeEntryId = item.NarrativeEntryId; SortOrder = item.SortOrder;
    }

    public ProgressionNodeViewModel(ProgressionProgramDefinition item, Point location)
    {
        Id = item.Id; Type = ProgressionNodeType.Program; CurrentLocation = location;
        Name = item.Name; Description = item.Description; Price = item.Price;
    }

    public ProgressionNodeViewModel(ProgressionSystemDefinition item, Point location)
    {
        Id = item.Id; Type = ProgressionNodeType.System; CurrentLocation = location;
        Name = item.Name; Description = item.Description;
    }

    public ProgressionNodeViewModel(NarrativeEntry item, Point location)
    {
        Id = item.Id; Type = ProgressionNodeType.NarrativeEvent; CurrentLocation = location;
        Name = item.Id; Description = item.Text; NarrativeText = item.Text;
        NarrativeAct = item.Act.ToString(); NarrativeMilestoneId = item.MilestoneId;
    }

    public void UpdateNarrativeEntry(NarrativeEntry item)
    {
        if (Type != ProgressionNodeType.NarrativeEvent)
            throw new InvalidOperationException("Only narrative event nodes can be updated from narrative content.");

        Id = item.Id;
        OnPropertyChanged(nameof(Id));
        Name = item.Id;
        Description = item.Text;
        NarrativeText = item.Text;
        NarrativeAct = item.Act.ToString();
        NarrativeMilestoneId = item.MilestoneId;
    }

    partial void OnIsSelectedChanged(bool value) => SelectionChanged?.Invoke(this, value);
    partial void OnNameChanged(string value) => OnPropertyChanged(nameof(Header));
    partial void OnDescriptionChanged(string value) => OnPropertyChanged(nameof(NodeDescription));

    public object ToDefinition() => Type switch
    {
        ProgressionNodeType.Capability => new ProgressionCapabilityDefinition { Id = Id, Name = Name, Description = Description },
        ProgressionNodeType.Milestone => new ProgressionMilestoneDefinition
        {
            Id = Id,
            Name = Name,
            Description = Description,
            GameplayEventId = GameplayEventId,
            NarrativeEntryId = NarrativeEntryId,
            SortOrder = SortOrder
        },
        ProgressionNodeType.Program => new ProgressionProgramDefinition { Id = Id, Name = Name, Description = Description, Price = Price },
        ProgressionNodeType.System => new ProgressionSystemDefinition { Id = Id, Name = Name, Description = Description },
        _ => throw new InvalidOperationException($"Unsupported progression node type '{Type}'.")
    };
}

public enum ProgressionNodeType { Milestone, NarrativeEvent, Capability, Program, System }

public sealed partial class ProgressionRelationshipViewModel : ObservableObject
{
    [ObservableProperty] private string from = string.Empty;
    [ObservableProperty] private string to = string.Empty;
    [ObservableProperty] private ProgressionRelationshipKind kind;
    public string Summary => $"{From} — {Kind} → {To}";
    partial void OnFromChanged(string value) => OnPropertyChanged(nameof(Summary));
    partial void OnToChanged(string value) => OnPropertyChanged(nameof(Summary));
    partial void OnKindChanged(ProgressionRelationshipKind value) => OnPropertyChanged(nameof(Summary));

    public ProgressionRelationshipDefinition ToDefinition() => new() { From = From, To = To, Kind = Kind };
}

public sealed partial class ProgressionConnectionViewModel(
    ProgressionConnectorViewModel source,
    ProgressionConnectorViewModel target,
    ProgressionRelationshipViewModel? relationship = null) : ObservableObject
{
    [ObservableProperty] private bool isSelected;
    public ProgressionConnectorViewModel Source { get; } = source;
    public ProgressionConnectorViewModel Target { get; } = target;
    public ProgressionRelationshipViewModel? Relationship { get; } = relationship;
    public bool IsSelectable => Relationship is not null;
}

public sealed class PendingProgressionConnectionViewModel(ProgressionEditorViewModel editor)
{
    public ICommand StartedCommand { get; } =
        new RelayCommand<ProgressionConnectorViewModel>(connector => editor.StartConnection(connector));

    public ICommand CompletedCommand { get; } =
        new RelayCommand<ProgressionConnectorViewModel>(connector => editor.CompleteConnection(connector));
}

public sealed partial class ProgressionEditorViewModel : ObservableObject
{
    private const double ColumnSpacing = 450;
    private const double TrackSpacing = 155;
    private bool suppressChanges;
    private int newNodeNumber;
    private ProgressionConnectorViewModel? pendingSource;
    private IReadOnlyCollection<NarrativeEntry> narrativeEntries = [];

    public ObservableCollection<ProgressionNodeViewModel> Nodes { get; } = [];
    public ObservableCollection<ProgressionConnectionViewModel> Connections { get; } = [];
    public ObservableCollection<ProgressionRelationshipViewModel> Relationships { get; } = [];
    public ObservableCollection<string> NodeIds { get; } = [];
    public IReadOnlyList<ProgressionRelationshipKind> RelationshipKinds { get; } = Enum.GetValues<ProgressionRelationshipKind>();
    public PendingProgressionConnectionViewModel PendingConnection { get; }
    public ICommand DisconnectConnectorCommand { get; }
    public ICommand RemoveConnectionCommand { get; }
    public ICommand DeleteSelectedConnectionsCommand { get; }

    [ObservableProperty] private ProgressionNodeViewModel? selectedNode;
    [ObservableProperty] private ProgressionRelationshipViewModel? selectedRelationship;

    [ObservableProperty] private bool isGraphView = true;
    private bool suppressListNavigation;
    private readonly List<ProgressionNodeViewModel> listSelectionPath = [];

    public ObservableCollection<ProgressionListColumnViewModel> ListColumns { get; } = [];
    public bool HasSelectedRelationship => SelectedRelationship is not null;
    public bool IsListView => !IsGraphView;
    public bool HasSelectedNode => SelectedNode is not null;
    public bool CanRemoveSelectedNode => SelectedNode is not null && SelectedNode.Type != ProgressionNodeType.NarrativeEvent;
    public event EventHandler? Changed;

    public ProgressionEditorViewModel()
    {
        PendingConnection = new PendingProgressionConnectionViewModel(this);
        DisconnectConnectorCommand = new RelayCommand<ProgressionConnectorViewModel>(Disconnect);
        RemoveConnectionCommand = new RelayCommand<ProgressionConnectionViewModel>(RemoveConnection);
        DeleteSelectedConnectionsCommand = new RelayCommand(DeleteSelectedConnections);
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SelectedRelationship))
            {
                OnPropertyChanged(nameof(HasSelectedRelationship));
                foreach (var connection in Connections.Where(item => item.Relationship is not null))
                    connection.IsSelected = ReferenceEquals(connection.Relationship, SelectedRelationship);
            }
            if (args.PropertyName == nameof(IsGraphView))
                OnPropertyChanged(nameof(IsListView));
            if (args.PropertyName == nameof(SelectedNode))
            {
                OnPropertyChanged(nameof(HasSelectedNode));
                OnPropertyChanged(nameof(CanRemoveSelectedNode));
            }
        };
    }

    [RelayCommand] private void ShowGraphView() => IsGraphView = true;
    [RelayCommand] private void ShowListView() => IsGraphView = false;

    [RelayCommand]
    private void Arrange()
    {
        ArrangeGraph();
    }

    public void ArrangeGraph()
    {
        var milestoneSortOrders = Nodes.Where(node => node.Type == ProgressionNodeType.Milestone)
            .ToDictionary(node => node.Id, node => node.SortOrder, StringComparer.Ordinal);
        var nodes = Nodes.Select(node => new ProgressionGraphNode(
            node.Id, GetColumn(node.Type), GetSortKey(node, milestoneSortOrders))).ToArray();
        var connections = Relationships.Select(item => new ProgressionGraphConnection(item.From, item.To))
            .Concat(Nodes.Where(node => node.Type == ProgressionNodeType.Milestone && !string.IsNullOrWhiteSpace(node.NarrativeEntryId))
                .Select(node => new ProgressionGraphConnection(node.Id, node.NarrativeEntryId)))
            .ToArray();
        var layout = ProgressionGraphLayout.Create(nodes, connections);
        foreach (var position in layout.Nodes)
        {
            var node = Nodes.First(item => item.Id == position.NodeId);
            node.CurrentLocation = new Point(140 + position.Column * ColumnSpacing, 100 + position.Track * TrackSpacing);
        }
    }

    private static string GetSortKey(
        ProgressionNodeViewModel node,
        IReadOnlyDictionary<string, int> milestoneSortOrders) => node.Type switch
        {
            ProgressionNodeType.Milestone => $"0|{node.SortOrder:D8}|{node.Id}|0",
            ProgressionNodeType.NarrativeEvent =>
                $"0|{(milestoneSortOrders.TryGetValue(node.NarrativeMilestoneId, out var order) ? order : int.MaxValue):D8}|{node.NarrativeMilestoneId}|1|{node.Id}",
            ProgressionNodeType.Capability => $"0|{node.Name}|{node.Id}",
            ProgressionNodeType.Program => $"1|{node.Name}|{node.Id}",
            _ => $"0|{node.Name}|{node.Id}"
        };

    private static int GetColumn(ProgressionNodeType type) => type switch
    {
        ProgressionNodeType.Milestone => 0,
        ProgressionNodeType.NarrativeEvent => 1,
        ProgressionNodeType.Capability or ProgressionNodeType.Program => 2,
        ProgressionNodeType.System => 3,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public void LoadDefinition(ProgressionContentDefinition definition, IEnumerable<NarrativeEntry>? entries = null)
    {
        ArgumentNullException.ThrowIfNull(definition);
        narrativeEntries = (entries ?? []).ToArray();
        _ = new NarrativeContentCatalog(narrativeEntries);
        suppressChanges = true;
        try
        {
            DetachAll();
            Nodes.Clear(); Relationships.Clear(); Connections.Clear(); NodeIds.Clear();

            AddNodes(definition.Milestones.Select(item =>
                new ProgressionNodeViewModel(item, new Point(0, 0))));
            AddNodes(narrativeEntries.Select(item =>
                new ProgressionNodeViewModel(item, new Point(0, 0))), includeInRelationships: false);
            AddNodes(definition.Capabilities.Select(item =>
                new ProgressionNodeViewModel(item, new Point(0, 0))));
            AddNodes(definition.Programs.Select(item =>
                new ProgressionNodeViewModel(item, new Point(0, 0))));
            AddNodes(definition.Systems.Select(item =>
                new ProgressionNodeViewModel(item, new Point(0, 0))));

            foreach (var item in definition.Relationships)
            {
                var relationship = new ProgressionRelationshipViewModel
                {
                    From = item.From,
                    To = item.To,
                    Kind = item.Kind
                };
                relationship.PropertyChanged += OnRelationshipChanged;
                Relationships.Add(relationship);
            }

            ArrangeGraph();
            RefreshGraph();
            SelectedNode = Nodes.FirstOrDefault();
            SelectedRelationship = Relationships.FirstOrDefault();
            RefreshSelectionHighlights();
            BuildInitialList();
        }
        finally { suppressChanges = false; }
    }

    public ProgressionContentDefinition ToDefinition()
    {
        var result = new ProgressionContentDefinition();
        foreach (var node in Nodes.Where(node => node.Type != ProgressionNodeType.NarrativeEvent))
        {
            switch (node.ToDefinition())
            {
                case ProgressionCapabilityDefinition item: result.Capabilities.Add(item); break;
                case ProgressionMilestoneDefinition item: result.Milestones.Add(item); break;
                case ProgressionProgramDefinition item: result.Programs.Add(item); break;
                case ProgressionSystemDefinition item: result.Systems.Add(item); break;
            }
        }
        result.Relationships = Relationships.Select(item => item.ToDefinition()).ToList();
        return result;
    }

    public void UpdateNarrativeEntries(IEnumerable<NarrativeEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var updated = entries.ToArray();
        _ = new NarrativeContentCatalog(updated);

        var nodes = Nodes.Where(node => node.Type == ProgressionNodeType.NarrativeEvent).ToArray();
        if (nodes.Length != updated.Length)
            throw new InvalidOperationException("The number of narrative events cannot change while the progression editor is open.");

        suppressChanges = true;
        try
        {
            narrativeEntries = updated;
            for (var index = 0; index < nodes.Length; index++)
                nodes[index].UpdateNarrativeEntry(updated[index]);
            RefreshGraph();
            RefreshSelectionHighlights();
        }
        finally
        {
            suppressChanges = false;
        }
    }

    public void Validate()
    {
        var definition = ToDefinition();
        ProgressionContentValidator.Validate(definition);
        _ = new ProgressionRuntimeCatalog(definition, narrativeEntries);
    }

    [RelayCommand] private void AddMilestone() => AddNode(ProgressionNodeType.Milestone);
    [RelayCommand] private void AddCapability() => AddNode(ProgressionNodeType.Capability);
    [RelayCommand] private void AddProgram() => AddNode(ProgressionNodeType.Program);
    [RelayCommand] private void AddSystem() => AddNode(ProgressionNodeType.System);

    internal void StartConnection(ProgressionConnectorViewModel? connector) => pendingSource = connector;

    internal void CompleteConnection(ProgressionConnectorViewModel? target)
    {
        var source = pendingSource;
        pendingSource = null;
        if (source is null || target is null || ReferenceEquals(source, target))
            return;

        var sourceNode = Nodes.FirstOrDefault(node => node.Outputs.Contains(source));
        var targetNode = Nodes.FirstOrDefault(node => node.Inputs.Contains(target));
        if (sourceNode is null || targetNode is null || !TryGetRelationshipKind(sourceNode.Type, targetNode.Type, out var kind))
            return;

        if (Relationships.Any(item => item.From == sourceNode.Id && item.To == targetNode.Id && item.Kind == kind))
            return;

        var relationship = new ProgressionRelationshipViewModel
        {
            From = sourceNode.Id,
            To = targetNode.Id,
            Kind = kind
        };
        relationship.PropertyChanged += OnRelationshipChanged;
        Relationships.Add(relationship);
        SelectedRelationship = relationship;
        RefreshGraph();
        RebuildListFromSelection();
        NotifyChanged();
    }

    private static bool TryGetRelationshipKind(ProgressionNodeType from, ProgressionNodeType to, out ProgressionRelationshipKind kind)
    {
        if (from == ProgressionNodeType.Milestone && to == ProgressionNodeType.Capability)
            kind = ProgressionRelationshipKind.Grants;
        else if (from == ProgressionNodeType.Capability && to == ProgressionNodeType.Program)
            kind = ProgressionRelationshipKind.Requires;
        else if (from == ProgressionNodeType.Program && to == ProgressionNodeType.System)
            kind = ProgressionRelationshipKind.Unlocks;
        else if (from == ProgressionNodeType.Capability && to == ProgressionNodeType.System)
            kind = ProgressionRelationshipKind.Uses;
        else
        {
            kind = default;
            return false;
        }

        return true;
    }

    [RelayCommand]
    private void RemoveNode()
    {
        if (SelectedNode is null || SelectedNode.Type == ProgressionNodeType.NarrativeEvent)
            return;

        var removedId = SelectedNode.Id;
        SelectedNode.SelectionChanged -= OnNodeSelectionChanged;
        SelectedNode.PropertyChanged -= OnNodePropertyChanged;
        Nodes.Remove(SelectedNode);
        NodeIds.Remove(removedId);

        foreach (var relationship in Relationships
                     .Where(item => item.From == removedId || item.To == removedId)
                     .ToList())
        {
            relationship.PropertyChanged -= OnRelationshipChanged;
            Relationships.Remove(relationship);
        }

        SelectedNode = Nodes.FirstOrDefault();
        SelectedRelationship = Relationships.FirstOrDefault();
        RefreshGraph();
        RebuildListFromSelection();
        NotifyChanged();
    }

    private void AddNode(ProgressionNodeType type)
    {
        string id;
        do { id = $"{type.ToString().ToLowerInvariant()}.new-{++newNodeNumber}"; }
        while (Nodes.Any(node => node.Id == id));

        var y = Nodes.Count == 0 ? 100 : Nodes.Max(node => node.CurrentLocation.Y) + TrackSpacing;
        var location = new Point(140 + GetColumn(type) * ColumnSpacing, y);
        ProgressionNodeViewModel node = type switch
        {
            ProgressionNodeType.Milestone => new(new ProgressionMilestoneDefinition
            { Id = id, Name = "New milestone", GameplayEventId = "", NarrativeEntryId = "" }, location),
            ProgressionNodeType.Capability => new(new ProgressionCapabilityDefinition { Id = id, Name = "New capability" }, location),
            ProgressionNodeType.Program => new(new ProgressionProgramDefinition { Id = id, Name = "New program" }, location),
            _ => new(new ProgressionSystemDefinition { Id = id, Name = "New system" }, location)
        };
        AddNode(node);
        node.IsSelected = true;
        RebuildListFromSelection();
        NotifyChanged();
    }

    private void AddNodes(IEnumerable<ProgressionNodeViewModel> nodes, bool includeInRelationships = true)
    {
        foreach (var node in nodes)
            AddNode(node, includeInRelationships);
    }

    private void AddNode(ProgressionNodeViewModel node, bool includeInRelationships = true)
    {
        node.SelectionChanged += OnNodeSelectionChanged;
        node.PropertyChanged += OnNodePropertyChanged;
        Nodes.Add(node);
        if (includeInRelationships)
            NodeIds.Add(node.Id);
    }

    private void DetachAll()
    {
        foreach (var node in Nodes)
        {
            node.SelectionChanged -= OnNodeSelectionChanged;
            node.PropertyChanged -= OnNodePropertyChanged;
        }
        foreach (var relationship in Relationships)
            relationship.PropertyChanged -= OnRelationshipChanged;
    }

    private void OnNodeSelectionChanged(ProgressionNodeViewModel node, bool selected)
    {
        if (selected)
        {
            // Set the new selection first so deselecting the previous node cannot clear it.
            SelectedNode = node;
            foreach (var other in Nodes.Where(item => !ReferenceEquals(item, node)))
                other.IsSelected = false;
        }
        else if (ReferenceEquals(SelectedNode, node))
        {
            SelectedNode = null;
        }

        RefreshSelectionHighlights();
        if (selected && !suppressListNavigation)
            RebuildListFromSelection();
    }

    private void RefreshSelectionHighlights()
    {
        var selected = SelectedNode;
        foreach (var node in Nodes)
            node.IsConnectedToSelected = selected is not null && !ReferenceEquals(node, selected) && AreConnected(selected, node);
    }

    private bool AreConnected(ProgressionNodeViewModel first, ProgressionNodeViewModel second)
    {
        if (first.Type == ProgressionNodeType.Milestone && first.NarrativeEntryId == second.Id)
            return true;
        if (second.Type == ProgressionNodeType.Milestone && second.NarrativeEntryId == first.Id)
            return true;

        return Relationships.Any(relationship =>
            (relationship.From == first.Id && relationship.To == second.Id) ||
            (relationship.From == second.Id && relationship.To == first.Id));
    }

    private void OnNodePropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (suppressChanges || args.PropertyName is nameof(ProgressionNodeViewModel.IsSelected) or nameof(ProgressionNodeViewModel.CurrentLocation))
            return;

        if (args.PropertyName == nameof(ProgressionNodeViewModel.NarrativeEntryId))
        {
            RefreshGraph();
            RefreshSelectionHighlights();
            RebuildListFromSelection();
        }
        else if (args.PropertyName == nameof(ProgressionNodeViewModel.Name))
        {
            RebuildListFromSelection();
        }
        NotifyChanged();
    }

    private void OnRelationshipChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (suppressChanges)
            return;
        RefreshGraph();
        RefreshSelectionHighlights();
        RebuildListFromSelection();
        NotifyChanged();
    }

    private void OnConnectionPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(ProgressionConnectionViewModel.IsSelected) ||
            sender is not ProgressionConnectionViewModel { IsSelected: true, Relationship: not null } connection)
            return;

        foreach (var other in Connections.Where(item => !ReferenceEquals(item, connection)))
            other.IsSelected = false;
        SelectedRelationship = connection.Relationship;
    }

    private void RemoveConnection(ProgressionConnectionViewModel? connection)
    {
        if (connection?.Relationship is null)
            return;
        RemoveRelationship(connection.Relationship);
    }

    private void DeleteSelectedConnections()
    {
        var selected = Connections.Where(connection => connection.IsSelected && connection.Relationship is not null)
            .Select(connection => connection.Relationship!).ToList();
        foreach (var relationship in selected)
            RemoveRelationship(relationship);
    }

    private void RemoveRelationship(ProgressionRelationshipViewModel relationship)
    {
        relationship.PropertyChanged -= OnRelationshipChanged;
        Relationships.Remove(relationship);
        if (ReferenceEquals(SelectedRelationship, relationship))
            SelectedRelationship = null;
        RefreshGraph();
        RebuildListFromSelection();
        NotifyChanged();
    }

    private void Disconnect(ProgressionConnectorViewModel? connector)
    {
        if (connector is null)
            return;
        var connections = Connections.Where(connection =>
            ReferenceEquals(connection.Source, connector) || ReferenceEquals(connection.Target, connector))
            .Where(connection => connection.Relationship is not null)
            .Select(connection => connection.Relationship!).ToList();
        foreach (var relationship in connections)
            RemoveRelationship(relationship);
    }

    public void SelectListNode(int columnIndex, ProgressionNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (columnIndex < 0 || columnIndex >= ListColumns.Count || !Nodes.Contains(node) ||
            !ListColumns[columnIndex].Groups.Any(group => group.Nodes.Contains(node)))
            return;

        while (ListColumns.Count > columnIndex + 1)
            ListColumns.RemoveAt(ListColumns.Count - 1);

        if (listSelectionPath.Count > columnIndex)
            listSelectionPath.RemoveRange(columnIndex, listSelectionPath.Count - columnIndex);
        listSelectionPath.Add(node);

        suppressListNavigation = true;
        try
        {
            if (node.IsSelected)
                SelectedNode = node;
            else
                node.IsSelected = true;

            foreach (var other in Nodes.Where(item => !ReferenceEquals(item, node)))
                other.IsSelected = false;
        }
        finally
        {
            suppressListNavigation = false;
        }

        RefreshSelectionHighlights();
        AppendDependentColumn(node, columnIndex + 1);
    }

    private void BuildInitialList()
    {
        ListColumns.Clear();
        var groups = Enum.GetValues<ProgressionNodeType>()
            .Select(type => new ProgressionListGroupViewModel(
                type switch
                {
                    ProgressionNodeType.Milestone => "Milestones",
                    ProgressionNodeType.NarrativeEvent => "Narrative events",
                    ProgressionNodeType.Capability => "Capabilities",
                    ProgressionNodeType.Program => "Programs",
                    ProgressionNodeType.System => "Systems",
                    _ => type.ToString()
                },
                Nodes.Where(node => node.Type == type)
                    .OrderBy(node => node.Name, StringComparer.CurrentCultureIgnoreCase),
                node => SelectListNode(0, node)))
            .Where(group => group.Nodes.Count > 0)
            .ToArray();

        ListColumns.Add(new ProgressionListColumnViewModel("All progression", groups));
    }

    private void RebuildListFromSelection()
    {
        // A selection made in the graph view has no list path to preserve.
        if (SelectedNode is not null &&
            (listSelectionPath.Count == 0 || !ReferenceEquals(listSelectionPath[^1], SelectedNode)))
        {
            listSelectionPath.Clear();
            listSelectionPath.Add(SelectedNode);
        }

        var path = listSelectionPath.ToArray();
        BuildInitialList();
        listSelectionPath.Clear();

        for (var index = 0; index < path.Length; index++)
        {
            var node = path[index];
            if (index == 0)
            {
                if (!ListColumns[0].Groups.Any(group => group.Nodes.Contains(node)))
                    break;
            }
            else
            {
                AppendDependentColumn(path[index - 1], index);
                if (!ListColumns[index].Groups.Any(group => group.Nodes.Contains(node)))
                {
                    ListColumns.RemoveAt(index);
                    break;
                }
            }

            listSelectionPath.Add(node);
        }

        if (listSelectionPath.Count > 0)
            AppendDependentColumn(listSelectionPath[^1], listSelectionPath.Count);
    }

    private void AppendDependentColumn(ProgressionNodeViewModel source, int columnIndex)
    {
        var dependentIds = Relationships
            .Where(relationship => relationship.From == source.Id)
            .Select(relationship => relationship.To)
            .ToHashSet(StringComparer.Ordinal);

        if (source.Type == ProgressionNodeType.Milestone &&
            !string.IsNullOrWhiteSpace(source.NarrativeEntryId))
            dependentIds.Add(source.NarrativeEntryId);

        var ancestors = listSelectionPath
            .Take(columnIndex)
            .Select(node => node.Id)
            .ToHashSet(StringComparer.Ordinal);

        var dependents = Nodes
            .Where(node => dependentIds.Contains(node.Id) && !ancestors.Contains(node.Id))
            .OrderBy(node => node.Type)
            .ThenBy(node => node.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        var group = new ProgressionListGroupViewModel(
            string.Empty,
            dependents,
            node => SelectListNode(columnIndex, node));
        ListColumns.Add(new ProgressionListColumnViewModel($"Depends on {source.Name}", [group]));
    }

    private void RefreshGraph()
    {
        Connections.Clear();
        foreach (var milestone in Nodes.Where(node => node.Type == ProgressionNodeType.Milestone))
        {
            var narrative = Nodes.FirstOrDefault(node => node.Type == ProgressionNodeType.NarrativeEvent && node.Id == milestone.NarrativeEntryId);
            if (narrative is not null)
                Connections.Add(new ProgressionConnectionViewModel(milestone.Outputs[0], narrative.Inputs[0]));
        }

        foreach (var relationship in Relationships)
        {
            var source = Nodes.FirstOrDefault(node => node.Id == relationship.From);
            var target = Nodes.FirstOrDefault(node => node.Id == relationship.To);
            if (source is not null && target is not null)
            {
                var connection = new ProgressionConnectionViewModel(source.Outputs[0], target.Inputs[0], relationship);
                connection.PropertyChanged += OnConnectionPropertyChanged;
                Connections.Add(connection);
            }
        }
    }

    private void NotifyChanged()
    {
        if (!suppressChanges)
            Changed?.Invoke(this, EventArgs.Empty);
    }
}
