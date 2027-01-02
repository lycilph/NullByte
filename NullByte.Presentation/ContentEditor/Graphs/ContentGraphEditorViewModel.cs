using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Schema;
using NullByte.Presentation.Shared.Dialogs;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.Graphs;

/// <summary>
/// Shared WPF/Nodify-free behaviour for editable content graphs: projection refresh,
/// session-only node positions, selection, inspector editing, search and camera state.
/// </summary>
public abstract partial class ContentGraphEditorViewModel : ObservableObject
{
    private readonly ContentPackWorkspace workspace;
    private readonly Action onChanged;
    private readonly IDialogService? dialogs;
    private readonly Dictionary<string, ContentGraphPoint> sessionPositions = new(StringComparer.Ordinal);
    private ContentGraphConnectorViewModel? pendingSourceConnector;
    private IReadOnlyList<ContentDiagnostic> currentDiagnostics = [];
    private bool suppressCameraTouch;
    private bool hasPendingSelection;
    private string? pendingSelectedNodeId;
    private string? pendingSelectedEdgeId;
    private string? pendingSelectedAttachmentId;

    protected ContentGraphEditorViewModel(
        ContentPackWorkspace workspace,
        Action onChanged,
        IDialogService? dialogs)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(onChanged);
        this.workspace = workspace;
        this.onChanged = onChanged;
        this.dialogs = dialogs;
    }

    protected ContentPackWorkspace Workspace => workspace;

    public ObservableCollection<ContentGraphNodeViewModel> Nodes { get; } = [];

    public ObservableCollection<ContentGraphEdgeViewModel> Edges { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectionCommand))]
    public partial ContentGraphNodeViewModel? SelectedNode { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectionCommand))]
    public partial ContentGraphEdgeViewModel? SelectedEdge { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(DeleteSelectionCommand))]
    public partial ContentGraphAttachmentViewModel? SelectedAttachment { get; set; }

    [ObservableProperty]
    public partial ContentDefinitionEditorViewModel? DefinitionEditor { get; set; }

    [ObservableProperty]
    public partial string? SelectedPropertyPath { get; set; }

    [ObservableProperty]
    public partial string InspectorTitle { get; set; } = "SELECTION";

    [ObservableProperty]
    public partial string InspectorIdentity { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectionStatus { get; set; } = "Nothing selected";

    [ObservableProperty]
    public partial string CountsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusMessage { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool SearchNoMatch { get; set; }

    [ObservableProperty]
    public partial ContentGraphPoint ViewportLocation { get; set; }

    [ObservableProperty]
    public partial double ViewportZoom { get; set; } = 1d;

    [ObservableProperty]
    public partial bool IsCameraTouched { get; set; }

    [ObservableProperty]
    public partial int FitRequest { get; set; }

    [ObservableProperty]
    public partial int CentreRequest { get; set; }

    [ObservableProperty]
    public partial ContentGraphPoint CentrePoint { get; set; }

    [ObservableProperty]
    public partial int ZoomInRequest { get; set; }

    [ObservableProperty]
    public partial int ZoomOutRequest { get; set; }

    [ObservableProperty]
    public partial double LayoutWidth { get; set; }

    [ObservableProperty]
    public partial double LayoutHeight { get; set; }

    public bool HasPendingConnection => pendingSourceConnector is not null;

    public string? PendingConnectionSourceNodeId => pendingSourceConnector?.NodeId;

    public bool PendingConnectionFromOutput => pendingSourceConnector?.IsOutput == true;

    public void BeginCameraMove() => suppressCameraTouch = true;

    public void EndCameraMove() => suppressCameraTouch = false;

    partial void OnViewportLocationChanged(ContentGraphPoint value)
    {
        if (!suppressCameraTouch)
            IsCameraTouched = true;
    }

    partial void OnViewportZoomChanged(double value)
    {
        if (!suppressCameraTouch)
            IsCameraTouched = true;
    }

    public void Refresh(IReadOnlyList<ContentDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        currentDiagnostics = diagnostics.ToArray();
        var projection = BuildProjection();
        var layout = ContentGraphLayoutEngine.Compute(projection);
        LayoutWidth = layout.Width;
        LayoutHeight = layout.Height;

        var existingNodes = Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        var nodeIds = projection.Nodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var stale in sessionPositions.Keys.Where(key => !nodeIds.Contains(key)).ToArray())
            sessionPositions.Remove(stale);

        var nodeViewModels = new Dictionary<string, ContentGraphNodeViewModel>(StringComparer.Ordinal);
        var orderedNodes = new List<ContentGraphNodeViewModel>(projection.Nodes.Count);
        foreach (var model in projection.Nodes)
        {
            var position = sessionPositions.TryGetValue(model.Id, out var sessionPosition)
                ? sessionPosition
                : layout.Positions.GetValueOrDefault(model.Id);
            var matched = FindMatchingDiagnostics(diagnostics, model.DefinitionId, model.JsonPath);
            if (existingNodes.TryGetValue(model.Id, out var nodeViewModel))
            {
                nodeViewModel.Update(model, position, matched);
            }
            else
            {
                nodeViewModel = new ContentGraphNodeViewModel(model, position, OnNodeMoved, matched);
            }
            nodeViewModels[model.Id] = nodeViewModel;
            orderedNodes.Add(nodeViewModel);
        }

        DecorateNodes(nodeViewModels);
        SyncCollection(Nodes, orderedNodes);

        var edgeViewModels = new List<ContentGraphEdgeViewModel>(projection.Edges.Count);
        foreach (var edge in projection.Edges)
        {
            if (!nodeViewModels.TryGetValue(edge.SourceId, out var source) ||
                !nodeViewModels.TryGetValue(edge.TargetId, out var target))
            {
                continue;
            }
            var matched = FindMatchingDiagnostics(diagnostics, null, edge.JsonPath);
            edgeViewModels.Add(new ContentGraphEdgeViewModel(edge, source, target, matched));
        }

        Edges.Clear();
        foreach (var edge in edgeViewModels)
            Edges.Add(edge);
        DecorateEdges(edgeViewModels);

        var selectedNodeId = hasPendingSelection ? pendingSelectedNodeId : SelectedNode?.Id;
        var selectedEdgeId = hasPendingSelection ? pendingSelectedEdgeId : SelectedEdge?.Id;
        var selectedAttachmentId = hasPendingSelection ? pendingSelectedAttachmentId : SelectedAttachment?.Id;
        hasPendingSelection = false;
        pendingSelectedNodeId = null;
        pendingSelectedEdgeId = null;
        pendingSelectedAttachmentId = null;

        foreach (var node in Nodes)
        {
            node.IsSelected = false;
            foreach (var attachment in node.Attachments)
                attachment.IsSelected = false;
        }
        foreach (var edge in Edges)
            edge.IsSelected = false;

        SelectedNode = selectedNodeId is not null ? nodeViewModels.GetValueOrDefault(selectedNodeId) : null;
        SelectedEdge = selectedEdgeId is not null
            ? edgeViewModels.FirstOrDefault(edge => string.Equals(edge.Id, selectedEdgeId, StringComparison.Ordinal))
            : null;
        SelectedAttachment = selectedAttachmentId is not null
            ? Nodes.SelectMany(node => node.Attachments).FirstOrDefault(attachment =>
                string.Equals(attachment.Id, selectedAttachmentId, StringComparison.Ordinal))
            : null;
        if (SelectedNode is not null)
            SelectedNode.IsSelected = true;
        if (SelectedEdge is not null)
            SelectedEdge.IsSelected = true;
        if (SelectedAttachment is not null)
            SelectedAttachment.IsSelected = true;

        UpdateInspector();
        ApplySearch();
        CountsText = BuildCountsText(projection);
        NotifyDeleteSelectionCanExecuteChanged();
        OnSelectionUpdated();
        OnRefreshCompleted();
    }

    [RelayCommand]
    public void SelectNode(ContentGraphNodeViewModel? node)
    {
        if (SelectedNode is not null)
            SelectedNode.IsSelected = false;
        if (SelectedEdge is not null)
            SelectedEdge.IsSelected = false;
        if (SelectedAttachment is not null)
            SelectedAttachment.IsSelected = false;
        SelectedEdge = null;
        SelectedAttachment = null;
        SelectedNode = node;
        if (node is not null)
            node.IsSelected = true;
        SelectedPropertyPath = null;
        UpdateInspector();
        NotifyDeleteSelectionCanExecuteChanged();
        OnSelectionUpdated();
    }

    [RelayCommand]
    public void SelectEdge(ContentGraphEdgeViewModel? edge)
    {
        if (SelectedNode is not null)
            SelectedNode.IsSelected = false;
        if (SelectedEdge is not null)
            SelectedEdge.IsSelected = false;
        if (SelectedAttachment is not null)
            SelectedAttachment.IsSelected = false;
        SelectedNode = null;
        SelectedAttachment = null;
        SelectedEdge = edge;
        if (edge is not null)
            edge.IsSelected = true;
        SelectedPropertyPath = null;
        UpdateInspector();
        NotifyDeleteSelectionCanExecuteChanged();
        OnSelectionUpdated();
    }

    [RelayCommand]
    public void SelectAttachment(ContentGraphAttachmentViewModel? attachment)
    {
        if (SelectedNode is not null)
            SelectedNode.IsSelected = false;
        if (SelectedEdge is not null)
            SelectedEdge.IsSelected = false;
        if (SelectedAttachment is not null)
            SelectedAttachment.IsSelected = false;
        SelectedNode = null;
        SelectedEdge = null;
        SelectedAttachment = attachment;
        if (attachment is not null)
            attachment.IsSelected = true;
        SelectedPropertyPath = null;
        UpdateInspector();
        NotifyDeleteSelectionCanExecuteChanged();
        OnSelectionUpdated();
    }

    public void ClearSelection() => SelectNode(null);

    protected void RefreshFromCurrentDiagnostics() => Refresh(currentDiagnostics);

    public virtual bool SelectForDiagnostic(ContentDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        var exactNode = Nodes.FirstOrDefault(candidate =>
            (!string.IsNullOrWhiteSpace(diagnostic.JsonPath) &&
             string.Equals(candidate.JsonPath, diagnostic.JsonPath, StringComparison.Ordinal)) ||
            (!string.IsNullOrWhiteSpace(diagnostic.DefinitionId) &&
             string.Equals(candidate.DefinitionId, diagnostic.DefinitionId, StringComparison.Ordinal)));
        var edge = Edges.FirstOrDefault(candidate =>
            MatchesDiagnostic(null, candidate.JsonPath, diagnostic) &&
            !string.IsNullOrWhiteSpace(diagnostic.JsonPath) &&
            (string.Equals(candidate.JsonPath, diagnostic.JsonPath, StringComparison.Ordinal) ||
             diagnostic.JsonPath.StartsWith(candidate.JsonPath + "/", StringComparison.Ordinal)));
        var prefixNode = Nodes.FirstOrDefault(candidate => MatchesDiagnostic(candidate.DefinitionId, candidate.JsonPath, diagnostic));
        if (exactNode is not null)
        {
            SelectNode(exactNode);
        }
        else if (edge is not null)
        {
            SelectEdge(edge);
        }
        else if (prefixNode is not null)
        {
            SelectNode(prefixNode);
        }
        else
        {
            return false;
        }
        SelectedPropertyPath = diagnostic.JsonPath;
        DefinitionEditor?.HighlightProperty(diagnostic.JsonPath);
        return true;
    }

    public void SelectFirstSearchMatch()
    {
        var match = Nodes.FirstOrDefault(node => !node.IsDimmed);
        if (match is null)
            return;
        SelectNode(match);
        CentreOnNode(match);
    }

    public void CentreOnNode(ContentGraphNodeViewModel node)
    {
        ArgumentNullException.ThrowIfNull(node);
        CentrePoint = new ContentGraphPoint(
            node.X + node.NodeWidth / 2d,
            node.Y + node.NodeHeight / 2d);
        CentreRequest++;
    }

    [RelayCommand]
    public void RequestFit()
    {
        IsCameraTouched = false;
        FitRequest++;
    }

    [RelayCommand]
    public void Layout()
    {
        sessionPositions.Clear();
        RefreshFromCurrentDiagnostics();
        IsCameraTouched = false;
        FitRequest++;
    }

    [RelayCommand]
    public void CentreOnSelection()
    {
        if (SelectedNode is not null)
        {
            CentreOnNode(SelectedNode);
            return;
        }
        if (SelectedEdge is not null)
        {
            var source = SelectedEdge.SourceNode;
            var target = SelectedEdge.TargetNode;
            CentrePoint = new ContentGraphPoint(
                ((source.X + source.NodeWidth / 2d) + (target.X + target.NodeWidth / 2d)) / 2d,
                ((source.Y + source.NodeHeight / 2d) + (target.Y + target.NodeHeight / 2d)) / 2d);
            CentreRequest++;
        }
    }

    [RelayCommand]
    public void ZoomIn()
    {
        IsCameraTouched = true;
        ZoomInRequest++;
    }

    [RelayCommand]
    public void ZoomOut()
    {
        IsCameraTouched = true;
        ZoomOutRequest++;
    }

    [RelayCommand]
    public void StartConnection(ContentGraphConnectorViewModel? connector)
    {
        pendingSourceConnector = connector;
        OnPropertyChanged(nameof(HasPendingConnection));
        OnPropertyChanged(nameof(PendingConnectionSourceNodeId));
        OnPropertyChanged(nameof(PendingConnectionFromOutput));
    }

    [RelayCommand]
    public void CompleteConnection(object? parameter)
    {
        ContentGraphConnectorViewModel? sourceConnector;
        ContentGraphConnectorViewModel? targetConnector;
        if (parameter is System.Runtime.CompilerServices.ITuple tuple && tuple.Length >= 2)
        {
            sourceConnector = tuple[0] as ContentGraphConnectorViewModel;
            targetConnector = tuple[1] as ContentGraphConnectorViewModel;
        }
        else
        {
            sourceConnector = pendingSourceConnector;
            targetConnector = parameter as ContentGraphConnectorViewModel;
        }
        ClearPendingConnection();
        if (sourceConnector is null || targetConnector is null)
            return;
        if (sourceConnector.IsOutput == targetConnector.IsOutput)
            return;

        var sourceNodeId = sourceConnector.IsOutput ? sourceConnector.NodeId : targetConnector.NodeId;
        var targetNodeId = sourceConnector.IsOutput ? targetConnector.NodeId : sourceConnector.NodeId;
        if (TryConnect(sourceNodeId, targetNodeId))
            CommitChange();
    }

    public void CompleteConnectionToNode(string targetNodeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetNodeId);
        var sourceConnector = pendingSourceConnector;
        ClearPendingConnection();
        if (sourceConnector is null || !sourceConnector.IsOutput ||
            string.Equals(sourceConnector.NodeId, targetNodeId, StringComparison.Ordinal))
        {
            return;
        }
        if (TryConnect(sourceConnector.NodeId, targetNodeId))
            CommitChange();
    }

    public void CompleteConnectionOnEmpty(ContentGraphPoint dropPoint)
    {
        var sourceConnector = pendingSourceConnector;
        ClearPendingConnection();
        if (sourceConnector is null || !sourceConnector.IsOutput)
            return;
        if (TryConnectToNewNode(sourceConnector.NodeId, dropPoint))
            CommitChange();
    }

    public void CancelConnection() => ClearPendingConnection();

    private void ClearPendingConnection()
    {
        pendingSourceConnector = null;
        OnPropertyChanged(nameof(HasPendingConnection));
        OnPropertyChanged(nameof(PendingConnectionSourceNodeId));
        OnPropertyChanged(nameof(PendingConnectionFromOutput));
    }

    [RelayCommand(CanExecute = nameof(CanDeleteSelection))]
    private async Task DeleteSelectionAsync()
    {
        await DeleteSelectionCoreAsync();
    }

    protected virtual bool CanDeleteSelection() => false;

    protected virtual Task DeleteSelectionCoreAsync() => Task.CompletedTask;

    protected abstract ContentGraphProjection BuildProjection();

    protected virtual bool TryConnect(string sourceNodeId, string targetNodeId) => false;

    protected virtual bool TryConnectToNewNode(string sourceNodeId, ContentGraphPoint dropPoint) => false;

    protected virtual ContentJsonNode? ResolveInspectorNode(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) => null;

    protected virtual ContentJsonNode? ResolveInspectorNode(ContentGraphAttachmentViewModel attachment) => null;

    protected virtual ContentJsonSchema? ResolveInspectorSchema(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) => null;

    protected virtual ContentJsonSchema? ResolveInspectorSchema(ContentGraphAttachmentViewModel attachment) => null;

    protected virtual string BuildInspectorTitle(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node is not null ? "NODE" : edge is not null ? "EDGE" : "SELECTION";

    protected virtual string BuildInspectorTitle(ContentGraphAttachmentViewModel attachment) => "ATTACHMENT";

    protected virtual string BuildInspectorIdentity(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node?.Label ?? edge?.Label ?? string.Empty;

    protected virtual string BuildInspectorIdentity(ContentGraphAttachmentViewModel attachment) => attachment.Label;

    protected virtual string BuildCountsText(ContentGraphProjection projection) =>
        $"{projection.Nodes.Count} nodes · {projection.Edges.Count} edges";

    protected virtual void DecorateNodes(IReadOnlyDictionary<string, ContentGraphNodeViewModel> nodes)
    {
    }

    protected virtual void DecorateEdges(IReadOnlyList<ContentGraphEdgeViewModel> edges)
    {
    }

    protected virtual void OnRefreshCompleted()
    {
    }

    protected virtual void OnSelectionUpdated()
    {
    }

    protected void SetPendingSelection(string? nodeId, string? edgeId)
    {
        hasPendingSelection = true;
        pendingSelectedNodeId = nodeId;
        pendingSelectedEdgeId = edgeId;
        pendingSelectedAttachmentId = null;
    }

    protected void SetPendingSelection(string? nodeId, string? edgeId, string? attachmentId)
    {
        hasPendingSelection = true;
        pendingSelectedNodeId = nodeId;
        pendingSelectedEdgeId = edgeId;
        pendingSelectedAttachmentId = attachmentId;
    }

    protected void NotifyDeleteSelectionCanExecuteChanged() => DeleteSelectionCommand.NotifyCanExecuteChanged();

    protected void SetSessionPosition(string nodeId, ContentGraphPoint position)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeId);
        sessionPositions[nodeId] = position;
    }

    protected void CommitChange() => onChanged();

    protected async Task<bool> ConfirmAndApplyAsync(CascadePlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.RequiresConfirmation)
        {
            if (dialogs is null)
                return false;
            var confirmed = await dialogs.ConfirmAsync(
                plan.Title,
                plan.BuildMessage(),
                "DELETE",
                "CANCEL");
            if (!confirmed)
                return false;
        }

        plan.Apply();
        CommitChange();
        return true;
    }

    private void OnNodeMoved(string nodeId, ContentGraphPoint position)
    {
        sessionPositions[nodeId] = position;
    }

    private void UpdateInspector()
    {
        var attachment = SelectedAttachment;
        var node = attachment is null && SelectedEdge is null ? SelectedNode : null;
        var edge = attachment is null ? SelectedEdge : null;
        InspectorTitle = attachment is not null
            ? BuildInspectorTitle(attachment)
            : BuildInspectorTitle(node, edge);
        InspectorIdentity = attachment is not null
            ? BuildInspectorIdentity(attachment)
            : BuildInspectorIdentity(node, edge);
        SelectionStatus = attachment is not null
            ? $"{attachment.Kind}: {attachment.Label}"
            : node is not null
                ? $"{node.KindLabel}: {node.Label}"
                : edge is not null
                    ? $"{edge.KindLabel}: {edge.SourceNode.Label} -> {edge.TargetNode.Label}"
                    : "Nothing selected";

        var target = attachment is not null
            ? ResolveInspectorNode(attachment)
            : ResolveInspectorNode(node, edge);
        if (target is null)
        {
            DefinitionEditor = null;
            return;
        }
        if (DefinitionEditor is not null && ReferenceEquals(DefinitionEditor.Node, target))
        {
            DefinitionEditor.HighlightProperty(SelectedPropertyPath);
            return;
        }
        DefinitionEditor = new ContentDefinitionEditorViewModel(
            target,
            OnInspectorEdited,
            attachment is not null
                ? ResolveInspectorSchema(attachment)
                : ResolveInspectorSchema(node, edge));
        DefinitionEditor.HighlightProperty(SelectedPropertyPath);
    }

    private void OnInspectorEdited()
    {
        onChanged();
    }

    private void ApplySearch()
    {
        var query = SearchText.Trim();
        var matchingIds = query.Length == 0
            ? Nodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal)
            : Nodes
                .Where(node => MatchesSearch(node, query))
                .Select(node => node.Id)
                .ToHashSet(StringComparer.Ordinal);
        foreach (var node in Nodes)
            node.IsDimmed = query.Length > 0 && !matchingIds.Contains(node.Id);
        foreach (var edge in Edges)
        {
            edge.IsDimmed = query.Length > 0 &&
                !matchingIds.Contains(edge.SourceNode.Id) &&
                !matchingIds.Contains(edge.TargetNode.Id);
        }
        SearchNoMatch = query.Length > 0 && matchingIds.Count == 0;
    }

    partial void OnSearchTextChanged(string value) => ApplySearch();

    private static bool MatchesSearch(ContentGraphNodeViewModel node, string query) =>
        node.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        node.Detail.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        node.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        node.KindLabel.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static void SyncCollection<T>(ObservableCollection<T> target, IReadOnlyList<T> ordered)
        where T : class
    {
        for (var targetIndex = 0; targetIndex < ordered.Count; targetIndex++)
        {
            var item = ordered[targetIndex];
            var currentIndex = -1;
            for (var currentCandidate = targetIndex; currentCandidate < target.Count; currentCandidate++)
            {
                if (ReferenceEquals(target[currentCandidate], item))
                {
                    currentIndex = currentCandidate;
                    break;
                }
            }

            if (currentIndex < 0)
                target.Insert(targetIndex, item);
            else if (currentIndex != targetIndex)
                target.Move(currentIndex, targetIndex);
        }
        while (target.Count > ordered.Count)
            target.RemoveAt(target.Count - 1);
    }

    private static IReadOnlyList<ContentDiagnostic> FindMatchingDiagnostics(
        IReadOnlyList<ContentDiagnostic> diagnostics,
        string? definitionId,
        string? jsonPath)
    {
        if (diagnostics.Count == 0)
            return [];
        return diagnostics
            .Where(diagnostic => MatchesDiagnostic(definitionId, jsonPath, diagnostic))
            .ToArray();
    }

    private static bool MatchesDiagnostic(string? definitionId, string? jsonPath, ContentDiagnostic diagnostic)
    {
        if (!string.IsNullOrWhiteSpace(definitionId) &&
            !string.IsNullOrWhiteSpace(diagnostic.DefinitionId) &&
            string.Equals(definitionId, diagnostic.DefinitionId, StringComparison.Ordinal))
        {
            return true;
        }
        if (jsonPath is null || string.IsNullOrWhiteSpace(diagnostic.JsonPath))
            return false;
        return string.Equals(diagnostic.JsonPath, jsonPath, StringComparison.Ordinal) ||
            diagnostic.JsonPath.StartsWith(jsonPath + "/", StringComparison.Ordinal);
    }
}
