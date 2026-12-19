using NullByte.Core.GameRuntime.Queries;

namespace NullByte.ViewModels.Workspace;

/// <summary>Rectangle in graph coordinates; a zero width means "nothing to draw".</summary>
public readonly record struct LayoutBounds(double X, double Y, double Width, double Height);

/// <summary>Result of a layered layout: where every server goes and which layer it sits in.</summary>
/// <param name="Positions">Top-left graph position of every server, including servers in the tray.</param>
/// <param name="LayerById">BFS layer from home; -1 for servers in the tray (unreachable from home).</param>
/// <param name="Tray">Outline of the unreachable-server tray; zero width when every server is reachable.</param>
/// <param name="Ranks">Position of each laid-out server within its layer. Feed back into the next layout so an unchanged topology never reshuffles.</param>
public sealed record NetworkLayout(
    IReadOnlyDictionary<Guid, (double X, double Y)> Positions,
    IReadOnlyDictionary<Guid, int> LayerById,
    LayoutBounds Tray,
    IReadOnlyDictionary<Guid, int> Ranks);

/// <summary>Breadth-first shortest paths from one root server over the discovered graph.</summary>
public sealed class NetworkShortestPaths
{
    private readonly Guid rootId;
    private readonly IReadOnlyDictionary<Guid, int> distances;
    private readonly IReadOnlyDictionary<Guid, Guid> predecessors;

    internal NetworkShortestPaths(
        Guid rootId,
        IReadOnlyDictionary<Guid, int> distances,
        IReadOnlyDictionary<Guid, Guid> predecessors)
    {
        this.rootId = rootId;
        this.distances = distances;
        this.predecessors = predecessors;
    }

    /// <summary>Hops from the root to <paramref name="serverId"/>; null when unreachable.</summary>
    public int? HopsTo(Guid serverId) => distances.TryGetValue(serverId, out var hops) ? hops : null;

    /// <summary>Shortest path root → target inclusive; empty when unreachable.</summary>
    public IReadOnlyList<Guid> PathTo(Guid targetId)
    {
        if (!distances.ContainsKey(targetId)) return [];
        if (targetId == rootId) return [rootId];

        var path = new List<Guid>();
        var cursor = targetId;
        while (true)
        {
            path.Add(cursor);
            if (cursor == rootId) break;
            cursor = predecessors[cursor];
        }

        path.Reverse();
        return path;
    }
}

/// <summary>
/// The discovered network as an undirected graph, with the derived data the Network Map needs: neighbours,
/// shortest paths and a layered layout. Pure and free of WPF types, so it is unit-testable on its own.
/// Core remains the authority; this only arranges what Core reported.
/// </summary>
public sealed class NetworkTopology
{
    private const double LayerSpacing = 300;
    private const double LayerPitchY = 150;
    private const double TrayPitchX = 214;
    private const double TrayPitchY = 92;
    private const double WorldTop = 70;

    private readonly IReadOnlyList<NetworkServerSummaryView> servers;
    private readonly Dictionary<Guid, HashSet<Guid>> adjacency;
    private readonly Dictionary<Guid, string> hostnames;

    private NetworkTopology(
        IReadOnlyList<NetworkServerSummaryView> servers,
        Dictionary<Guid, HashSet<Guid>> adjacency,
        Dictionary<Guid, string> hostnames)
    {
        this.servers = servers;
        this.adjacency = adjacency;
        this.hostnames = hostnames;
    }

    /// <summary>
    /// Defensively symmetrised adjacency: a link listed from either side connects both nodes.
    /// Only discovered-to-discovered links are kept; self links are ignored.
    /// </summary>
    public static NetworkTopology Create(IReadOnlyList<NetworkServerSummaryView> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);

        var known = servers.ToDictionary(server => server.Id);
        var adjacency = servers.ToDictionary(server => server.Id, _ => new HashSet<Guid>());
        foreach (var server in servers)
        {
            foreach (var connectedId in server.ConnectedDiscoveredServerIds)
            {
                if (!known.ContainsKey(connectedId) || connectedId == server.Id) continue;
                adjacency[server.Id].Add(connectedId);
                adjacency[connectedId].Add(server.Id);
            }
        }

        return new NetworkTopology(
            servers,
            adjacency,
            servers.ToDictionary(server => server.Id, server => server.Hostname));
    }

    public IReadOnlyCollection<Guid> NeighbourIds(Guid serverId) => adjacency[serverId];

    public NetworkShortestPaths ShortestPathsFrom(Guid rootId)
    {
        var (distances, predecessors) = BreadthFirst(rootId);
        return new NetworkShortestPaths(rootId, distances, predecessors);
    }

    /// <summary>
    /// Layered layout: BFS depth from home is the horizontal layer, ordering within a layer is refined by
    /// barycentre sweeps starting from <paramref name="previousRanks"/> (so an unchanged topology never
    /// reshuffles), and servers with no path from home go to a tray below the layers.
    /// <paramref name="previousRanks"/> is not modified; the new ranks are returned in the result.
    /// </summary>
    public NetworkLayout ComputeLayout(Guid homeId, IReadOnlyDictionary<Guid, int> previousRanks)
    {
        ArgumentNullException.ThrowIfNull(previousRanks);

        var (depths, _) = BreadthFirst(homeId);

        var layers = depths
            .GroupBy(pair => pair.Value)
            .OrderBy(group => group.Key)
            .Select(group => group.Select(pair => pair.Key).ToList())
            .ToList();
        var maxDepth = layers.Count - 1;
        var maxLayerCount = layers.Count == 0 ? 0 : layers.Max(layer => layer.Count);

        // Initial order: previously ranked servers keep their relative order;
        // new servers append by hostname and are placed by the sweeps below.
        foreach (var layer in layers)
        {
            var known = layer
                .Where(previousRanks.ContainsKey)
                .OrderBy(id => previousRanks[id])
                .ThenBy(id => hostnames[id], StringComparer.OrdinalIgnoreCase)
                .ToList();
            var unknown = layer
                .Where(id => !previousRanks.ContainsKey(id))
                .OrderBy(id => hostnames[id], StringComparer.OrdinalIgnoreCase)
                .ToList();
            layer.Clear();
            layer.AddRange(known);
            layer.AddRange(unknown);
        }

        for (var round = 0; round < 2; round++)
        {
            for (var layerIndex = 1; layerIndex < layers.Count; layerIndex++)
                ReorderByBarycentre(layers[layerIndex], layers[layerIndex - 1]);
            for (var layerIndex = layers.Count - 2; layerIndex >= 0; layerIndex--)
                ReorderByBarycentre(layers[layerIndex], layers[layerIndex + 1]);
        }

        var positions = new Dictionary<Guid, (double X, double Y)>();
        var layerById = new Dictionary<Guid, int>();
        var ranks = new Dictionary<Guid, int>();
        for (var layerIndex = 0; layerIndex < layers.Count; layerIndex++)
        {
            var layer = layers[layerIndex];
            var startY = WorldTop + (maxLayerCount - layer.Count) * LayerPitchY / 2.0;
            for (var index = 0; index < layer.Count; index++)
            {
                var id = layer[index];
                positions[id] = (80 + layerIndex * LayerSpacing, startY + index * LayerPitchY);
                layerById[id] = layerIndex;
                ranks[id] = index;
            }
        }

        var trayIds = servers
            .Where(server => !depths.ContainsKey(server.Id))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => server.Id)
            .ToList();
        var tray = new LayoutBounds();
        if (trayIds.Count > 0)
        {
            var layerAreaWidth = Math.Max(800, (maxDepth + 1) * LayerSpacing);
            var columns = Math.Max(1, (int)(layerAreaWidth / TrayPitchX));
            var rows = (int)Math.Ceiling(trayIds.Count / (double)columns);
            var trayX = 64;
            var trayY = WorldTop + maxLayerCount * LayerPitchY + 40;
            tray = new LayoutBounds(trayX, trayY, columns * TrayPitchX + 32, 40 + rows * TrayPitchY + 16);

            for (var index = 0; index < trayIds.Count; index++)
            {
                var column = index % columns;
                var row = index / columns;
                positions[trayIds[index]] = (trayX + 16 + column * TrayPitchX, trayY + 36 + row * TrayPitchY);
                layerById[trayIds[index]] = -1;
            }
        }

        return new NetworkLayout(positions, layerById, tray, ranks);
    }

    private (Dictionary<Guid, int> Distances, Dictionary<Guid, Guid> Predecessors) BreadthFirst(Guid rootId)
    {
        var distances = new Dictionary<Guid, int> { [rootId] = 0 };
        var predecessors = new Dictionary<Guid, Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(rootId);

        while (queue.TryDequeue(out var currentId))
        {
            // Hostname order keeps predecessor choices deterministic across loads.
            foreach (var neighbourId in adjacency[currentId].OrderBy(id => hostnames[id], StringComparer.OrdinalIgnoreCase))
            {
                if (distances.ContainsKey(neighbourId)) continue;
                distances[neighbourId] = distances[currentId] + 1;
                predecessors[neighbourId] = currentId;
                queue.Enqueue(neighbourId);
            }
        }

        return (distances, predecessors);
    }

    private void ReorderByBarycentre(List<Guid> layer, List<Guid> referenceLayer)
    {
        if (layer.Count < 2) return;

        var referenceIndex = referenceLayer
            .Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);
        var currentIndex = layer
            .Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);

        var keys = new Dictionary<Guid, double>();
        foreach (var id in layer)
        {
            var neighbourIndices = adjacency[id]
                .Where(referenceIndex.ContainsKey)
                .Select(neighbourId => referenceIndex[neighbourId])
                .OrderBy(index => index)
                .ToList();
            keys[id] = neighbourIndices.Count == 0
                ? currentIndex[id]
                : neighbourIndices.Count % 2 == 1
                    ? neighbourIndices[neighbourIndices.Count / 2]
                    : (neighbourIndices[neighbourIndices.Count / 2 - 1] + neighbourIndices[neighbourIndices.Count / 2]) / 2.0;
        }

        layer.Sort((a, b) =>
        {
            var byKey = keys[a].CompareTo(keys[b]);
            if (byKey != 0) return byKey;
            var byCurrent = currentIndex[a].CompareTo(currentIndex[b]);
            if (byCurrent != 0) return byCurrent;
            return string.Compare(hostnames[a], hostnames[b], StringComparison.OrdinalIgnoreCase);
        });
    }
}
