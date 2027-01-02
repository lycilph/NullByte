using NullByte.Presentation.ContentEditor.Documents;

namespace NullByte.Presentation.ContentEditor.Graphs;

public static class ServerGraphProjector
{
    public const string ServersSection = "network.servers";
    public const string ConnectionsSection = "network.connections";
    public const string SetupSection = "network.setup";

    public static ContentGraphProjection Project(ContentPackWorkspace workspace)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        var root = ContentGraphJson.Root(workspace, ServersSection);
        var servers = ContentGraphJson.Array(root, "servers");
        var homeServerId = ContentGraphJson.String(ContentGraphJson.Root(workspace, SetupSection), "homeServerId");

        var nodes = new List<ContentGraphNode>();
        var nodesById = new Dictionary<string, ContentGraphNode>(StringComparer.Ordinal);
        var serverNodeIds = new Dictionary<string, string>(StringComparer.Ordinal);
        if (servers is not null)
        {
            for (var index = 0; index < servers.Items.Count; index++)
            {
                if (servers.Items[index].Value is not ContentJsonObject server)
                    continue;
                var id = ContentGraphJson.String(server, "id") ?? string.Empty;
                var hostname = ContentGraphJson.String(server, "hostname") ?? string.Empty;
                var nodeId = string.IsNullOrWhiteSpace(id)
                    ? $"server:#{index}"
                    : $"server:{id}";
                while (nodesById.ContainsKey(nodeId))
                    nodeId = $"{nodeId}@{index}";
                if (!string.IsNullOrWhiteSpace(id))
                    serverNodeIds.TryAdd(id, nodeId);
                var label = !string.IsNullOrWhiteSpace(hostname)
                    ? hostname
                    : !string.IsNullOrWhiteSpace(id)
                        ? id
                        : $"Server {index}";
                var node = new ContentGraphNode(
                    nodeId,
                    label,
                    BuildServerDetail(server, id),
                    "SERVER",
                    "network.servers",
                    string.IsNullOrWhiteSpace(id) ? null : id,
                    $"/servers/{index}",
                    Badge: string.Equals(id, homeServerId, StringComparison.Ordinal) ? "HOME" : string.Empty);
                nodes.Add(node);
                nodesById[nodeId] = node;
            }
        }

        var edges = new List<ContentGraphEdge>();
        var connectionsRoot = ContentGraphJson.Root(workspace, ConnectionsSection);
        var connections = ContentGraphJson.Array(connectionsRoot, "connections");
        if (connections is not null)
        {
            for (var index = 0; index < connections.Items.Count; index++)
            {
                if (connections.Items[index].Value is not ContentJsonObject connection)
                    continue;
                var from = ContentGraphJson.String(connection, "from");
                var to = ContentGraphJson.String(connection, "to");
                var sourceId = ResolveEndpoint(from, "from", index, serverNodeIds, nodes, nodesById);
                var targetId = ResolveEndpoint(to, "to", index, serverNodeIds, nodes, nodesById);
                var invalid = sourceId.StartsWith("missing:", StringComparison.Ordinal) ||
                    targetId.StartsWith("missing:", StringComparison.Ordinal) ||
                    string.Equals(sourceId, targetId, StringComparison.Ordinal);
                edges.Add(new ContentGraphEdge(
                    $"connection:{index}",
                    sourceId,
                    targetId,
                    string.Empty,
                    "CONNECTION",
                    $"/connections/{index}",
                    invalid));
            }
        }

        return new ContentGraphProjection(nodes, edges);
    }

    public static string NodeId(string serverId) => $"server:{serverId}";

    public static string? ReadConnectionEndpoint(ContentJsonObject connection, string property) =>
        ContentGraphJson.String(connection, property);

    private static string ResolveEndpoint(
        string? raw,
        string property,
        int connectionIndex,
        IReadOnlyDictionary<string, string> serverNodeIds,
        List<ContentGraphNode> nodes,
        Dictionary<string, ContentGraphNode> nodesById)
    {
        if (!string.IsNullOrWhiteSpace(raw) && serverNodeIds.TryGetValue(raw, out var existing))
            return existing;
        var placeholderKey = string.IsNullOrWhiteSpace(raw)
            ? $"missing:#{property}-{connectionIndex}"
            : $"missing:{raw}";
        if (nodesById.ContainsKey(placeholderKey))
            return placeholderKey;
        var placeholder = new ContentGraphNode(
            placeholderKey,
            string.IsNullOrWhiteSpace(raw) ? $"(missing {property})" : raw,
            "Missing server reference",
            "MISSING",
            null,
            string.IsNullOrWhiteSpace(raw) ? null : raw,
            null,
            IsMissingReference: true,
            Badge: "MISSING");
        nodes.Add(placeholder);
        nodesById[placeholderKey] = placeholder;
        return placeholderKey;
    }

    private static string BuildServerDetail(ContentJsonObject server, string id)
    {
        var parts = new List<string>();
        if (ContentGraphJson.RawString(server, "ramGb") is { } ram)
            parts.Add($"{ram} GB");
        if (ContentGraphJson.RawString(server, "requiredHackingLevel") is { } level)
            parts.Add($"Hack {level}");
        if (server.Get("ports") is ContentJsonArray { Items.Count: > 0 } ports)
            parts.Add($"{ports.Items.Count} port{(ports.Items.Count == 1 ? string.Empty : "s")}");
        if (server.Get("startingRootAccess") is ContentJsonScalar { Kind: ContentJsonNodeKind.Boolean, BooleanValue: true })
            parts.Add("Root");
        if (parts.Count == 0 && !string.IsNullOrWhiteSpace(id))
            parts.Add(id);
        return string.Join(" · ", parts);
    }
}
