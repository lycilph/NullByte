using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Documents;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.ContentEditor.Schema;
using NullByte.Presentation.Shared.Dialogs;

namespace NullByte.Presentation.ContentEditor.Graphs;

public sealed partial class ServerGraphEditorViewModel : ContentGraphEditorViewModel
{
    private readonly ContentTypeRegistration registration;

    public ServerGraphEditorViewModel(
        ContentPackWorkspace workspace,
        ContentTypeRegistration registration,
        Action onChanged,
        IDialogService? dialogs)
        : base(workspace, onChanged, dialogs)
    {
        ArgumentNullException.ThrowIfNull(registration);
        this.registration = registration;
    }

    protected override ContentGraphProjection BuildProjection() => ServerGraphProjector.Project(Workspace);

    protected override ContentJsonNode? ResolveInspectorNode(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node is null ? null : ContentGraphJson.ResolveObject(Workspace, ServerGraphProjector.ServersSection, node.JsonPath);

    protected override ContentJsonSchema? ResolveInspectorSchema(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node is null
            ? null
            : ContentJsonSchemaCatalog.GetDefinitionSchema(ServerGraphProjector.ServersSection, "/servers");

    protected override string BuildInspectorIdentity(ContentGraphNodeViewModel? node, ContentGraphEdgeViewModel? edge) =>
        node?.Label ??
        (edge is null ? string.Empty : $"{edge.SourceNode.Label} -> {edge.TargetNode.Label}");

    protected override string BuildCountsText(ContentGraphProjection projection) =>
        $"{projection.Nodes.Count} servers · {projection.Edges.Count} connections";

    protected override bool CanDeleteSelection() => SelectedNode is not null || SelectedEdge is not null;

    protected override void OnSelectionUpdated() => DuplicateNodeCommand.NotifyCanExecuteChanged();

    protected override bool TryConnect(string sourceNodeId, string targetNodeId)
    {
        var source = Nodes.FirstOrDefault(node => string.Equals(node.Id, sourceNodeId, StringComparison.Ordinal));
        var target = Nodes.FirstOrDefault(node => string.Equals(node.Id, targetNodeId, StringComparison.Ordinal));
        if (source is null || target is null)
            return false;
        if (source.IsMissingReference || target.IsMissingReference ||
            string.IsNullOrWhiteSpace(source.DefinitionId) || string.IsNullOrWhiteSpace(target.DefinitionId))
        {
            StatusMessage = "Both ends of a connection must be existing servers.";
            return false;
        }
        if (string.Equals(source.DefinitionId, target.DefinitionId, StringComparison.Ordinal))
        {
            StatusMessage = "A server cannot connect to itself.";
            return false;
        }

        var connections = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.ConnectionsSection),
            "connections");
        if (connections is null)
        {
            StatusMessage = "The network connections document is not available.";
            return false;
        }
        foreach (var item in connections.Items)
        {
            if (item.Value is not ContentJsonObject connection)
                continue;
            if (string.Equals(ContentGraphJson.String(connection, "from"), source.DefinitionId, StringComparison.Ordinal) &&
                string.Equals(ContentGraphJson.String(connection, "to"), target.DefinitionId, StringComparison.Ordinal))
            {
                StatusMessage = "That connection already exists.";
                return false;
            }
        }

        connections.Add(new ContentJsonObject()
            .Set("from", ContentJsonScalar.FromString(source.DefinitionId))
            .Set("to", ContentJsonScalar.FromString(target.DefinitionId)));
        SetPendingSelection(null, $"connection:{connections.Items.Count - 1}");
        StatusMessage = string.Empty;
        return true;
    }

    [RelayCommand]
    public void CreateNode()
    {
        var servers = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.ServersSection),
            "servers");
        if (servers is null)
        {
            StatusMessage = "The server document is not available.";
            return;
        }

        var identity = ContentNodeFactory.NextUniqueId(servers, registration, "new");
        var schema = ContentJsonSchemaCatalog.GetDefinitionSchema(ServerGraphProjector.ServersSection, "/servers");
        var node = ContentNodeFactory.CreateDefinitionNode(registration, identity, schema);
        servers.Add(node);
        StatusMessage = string.Empty;
        SetPendingSelection(ServerGraphProjector.NodeId(identity), null);
        CommitChange();
    }

    private bool CanDuplicateNode() => SelectedNode is not null && !SelectedNode.IsMissingReference;

    [RelayCommand(CanExecute = nameof(CanDuplicateNode))]
    public void DuplicateNode()
    {
        var servers = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.ServersSection),
            "servers");
        if (servers is null || SelectedNode is null)
            return;
        var source = ContentGraphJson.ResolveObject(
            Workspace,
            ServerGraphProjector.ServersSection,
            SelectedNode.JsonPath);
        if (source is null)
            return;
        var sourceIndex = FindItemIndex(servers, source);
        if (sourceIndex < 0)
            return;

        var existingId = ContentGraphJson.String(source, "id") ?? string.Empty;
        var newId = ContentNodeFactory.NextUniqueId(
            servers,
            registration,
            existingId.Length == 0 ? "copy" : $"{existingId}-copy");
        var clone = source.Clone();
        clone.Set("id", ContentJsonScalar.FromString(newId));
        servers.Insert(sourceIndex + 1, clone);
        StatusMessage = string.Empty;
        SetPendingSelection(ServerGraphProjector.NodeId(newId), null);
        CommitChange();
    }

    protected override async Task DeleteSelectionCoreAsync()
    {
        if (SelectedEdge is not null)
        {
            await DeleteEdgeAsync(SelectedEdge);
            return;
        }
        if (SelectedNode is not null)
            await DeleteNodeAsync(SelectedNode);
    }

    private async Task DeleteEdgeAsync(ContentGraphEdgeViewModel edge)
    {
        var connections = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.ConnectionsSection),
            "connections");
        var connection = ContentGraphJson.ResolveObject(
            Workspace,
            ServerGraphProjector.ConnectionsSection,
            edge.JsonPath);
        if (connections is null || connection is null)
        {
            StatusMessage = "The connection could not be found.";
            return;
        }

        var plan = new CascadePlan(
            "Disconnect server",
            $"Connection '{edge.SourceNode.Label}' -> '{edge.TargetNode.Label}' will be removed.",
            [],
            () =>
            {
                ContentGraphJson.RemoveReference(connections, connection);
                SetPendingSelection(null, null);
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }

    private async Task DeleteNodeAsync(ContentGraphNodeViewModel node)
    {
        var servers = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.ServersSection),
            "servers");
        var server = ContentGraphJson.ResolveObject(
            Workspace,
            ServerGraphProjector.ServersSection,
            node.JsonPath);
        if (servers is null || server is null)
        {
            StatusMessage = "The server could not be found.";
            return;
        }

        var serverId = ContentGraphJson.String(server, "id") ?? string.Empty;
        var hostname = ContentGraphJson.String(server, "hostname") ?? string.Empty;
        var homeServerId = ContentGraphJson.String(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.SetupSection),
            "homeServerId");
        if (!string.IsNullOrWhiteSpace(serverId) &&
            string.Equals(serverId, homeServerId, StringComparison.Ordinal))
        {
            StatusMessage = "The home server cannot be deleted; network.json requires a valid homeServerId.";
            return;
        }

        var label = node.Label;
        var additionalRemovals = new List<string>();
        var connections = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.ConnectionsSection),
            "connections");
        var connectionRemovals = new List<ContentJsonObject>();
        var labelsByServerId = ReadServerLabels();
        if (connections is not null && !string.IsNullOrWhiteSpace(serverId))
        {
            foreach (var item in connections.Items)
            {
                if (item.Value is not ContentJsonObject connection)
                    continue;
                var from = ContentGraphJson.String(connection, "from");
                var to = ContentGraphJson.String(connection, "to");
                if (!string.Equals(from, serverId, StringComparison.Ordinal) &&
                    !string.Equals(to, serverId, StringComparison.Ordinal))
                {
                    continue;
                }
                connectionRemovals.Add(connection);
                var fromLabel = labelsByServerId.GetValueOrDefault(from ?? string.Empty, from ?? "?");
                var toLabel = labelsByServerId.GetValueOrDefault(to ?? string.Empty, to ?? "?");
                additionalRemovals.Add($"Connection {fromLabel} -> {toLabel}");
            }
        }

        var files = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, "network.files"),
            "files");
        var fileRemovals = new List<ContentJsonObject>();
        if (files is not null && !string.IsNullOrWhiteSpace(serverId))
        {
            foreach (var item in files.Items)
            {
                if (item.Value is not ContentJsonObject file)
                    continue;
                if (!string.Equals(ContentGraphJson.String(file, "serverId"), serverId, StringComparison.Ordinal))
                    continue;
                fileRemovals.Add(file);
                var path = ContentGraphJson.String(file, "path") ?? "(no path)";
                additionalRemovals.Add($"Network file {path}");
            }
        }

        var discoveries = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, "narrative.discoveries"),
            "discoveries");
        var discoveryRemovals = new List<ContentJsonObject>();
        if (discoveries is not null && !string.IsNullOrWhiteSpace(hostname))
        {
            foreach (var item in discoveries.Items)
            {
                if (item.Value is not ContentJsonObject discovery)
                    continue;
                if (!string.Equals(ContentGraphJson.String(discovery, "hostname"), hostname, StringComparison.OrdinalIgnoreCase))
                    continue;
                discoveryRemovals.Add(discovery);
                var discoveryId = ContentGraphJson.String(discovery, "id") ?? "(no id)";
                additionalRemovals.Add($"Discovery {discoveryId} on {hostname}");
            }
        }

        var factionRequirementRemovals = new Dictionary<ContentJsonArray, List<int>>();
        var factions = ContentGraphJson.Array(ContentGraphJson.Root(Workspace, "factions"), "factions");
        if (factions is not null && !string.IsNullOrWhiteSpace(hostname))
        {
            foreach (var item in factions.Items)
            {
                if (item.Value is not ContentJsonObject faction)
                    continue;
                if (faction.Get("requirements") is not ContentJsonObject requirements)
                    continue;
                if (requirements.Get("backdooredServers") is not ContentJsonArray backdoored)
                    continue;
                for (var index = 0; index < backdoored.Items.Count; index++)
                {
                    if (backdoored.Items[index].Value is not ContentJsonScalar { Kind: ContentJsonNodeKind.String } scalar ||
                        !string.Equals(scalar.StringValue, hostname, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (!factionRequirementRemovals.TryGetValue(backdoored, out var indices))
                    {
                        indices = [];
                        factionRequirementRemovals[backdoored] = indices;
                    }
                    indices.Add(index);
                    var factionId = ContentGraphJson.String(faction, "id") ?? "(no id)";
                    additionalRemovals.Add($"Faction {factionId} backdoored server requirement {hostname}");
                }
            }
        }

        var additionalDescriptions = additionalRemovals.ToArray();
        var plan = new CascadePlan(
            "Delete server",
            $"Server '{label}' ({serverId}) will be removed.",
            additionalDescriptions,
            () =>
            {
                ContentGraphJson.RemoveReference(servers, server);
                if (connections is not null)
                {
                    foreach (var connection in connectionRemovals)
                        ContentGraphJson.RemoveReference(connections, connection);
                }
                if (files is not null)
                {
                    foreach (var file in fileRemovals)
                        ContentGraphJson.RemoveReference(files, file);
                }
                if (discoveries is not null)
                {
                    foreach (var discovery in discoveryRemovals)
                        ContentGraphJson.RemoveReference(discoveries, discovery);
                }
                foreach (var (array, indices) in factionRequirementRemovals)
                {
                    foreach (var index in indices.OrderByDescending(value => value))
                    {
                        if (index < array.Items.Count)
                            array.RemoveAt(index);
                    }
                }
                SetPendingSelection(null, null);
            });
        StatusMessage = string.Empty;
        await ConfirmAndApplyAsync(plan);
    }


    private Dictionary<string, string> ReadServerLabels()
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        var servers = ContentGraphJson.Array(
            ContentGraphJson.Root(Workspace, ServerGraphProjector.ServersSection),
            "servers");
        if (servers is null)
            return labels;
        foreach (var item in servers.Items)
        {
            if (item.Value is not ContentJsonObject server)
                continue;
            var id = ContentGraphJson.String(server, "id");
            if (string.IsNullOrWhiteSpace(id))
                continue;
            labels.TryAdd(id, ContentGraphJson.String(server, "hostname") ?? id);
        }
        return labels;
    }

    private static int FindItemIndex(ContentJsonArray array, ContentJsonNode node)
    {
        for (var index = 0; index < array.Items.Count; index++)
        {
            if (ReferenceEquals(array.Items[index].Value, node))
                return index;
        }
        return -1;
    }
}
