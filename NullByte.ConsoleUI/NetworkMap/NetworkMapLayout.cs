using NullByte.Core.Domain;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>A server's position in the home-centred network map.</summary>
public sealed record NetworkMapNode(
    ServerId Id,
    string Hostname,
    NetworkServerType Type,
    bool IsHome,
    bool IsCurrent,
    int Layer,
    int X,
    int Y,
    int Width);

/// <summary>
/// A deterministic force-directed arrangement of the discovered network.
/// The home server is pinned at the centre while connections attract and
/// unrelated servers repel each other.
/// </summary>
public sealed record NetworkMapLayout(
    IReadOnlyList<NetworkMapNode> Nodes,
    IReadOnlyList<DiscoveredNetworkConnection> Connections,
    int Width,
    int Height)
{
    private const double InitialRadius = 18;
    private const double LayerSpacing = 14;
    private const double AttractionStrength = 0.055;
    private const double RepulsionStrength = 700;
    private const double RadialStrength = 0.012;
    private const int Iterations = 220;
    private const double MaximumStep = 2;
    private const int NodeGap = 2;
    private const int CanvasMargin = 3;

    public static NetworkMapLayout Create(DiscoveredNetworkSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var servers = snapshot.Servers.ToDictionary(server => server.Id);
        if (!servers.ContainsKey(snapshot.HomeServerId))
            throw new ArgumentException("The discovered network must contain the home server.", nameof(snapshot));

        var neighbors = servers.Keys.ToDictionary(id => id, _ => new List<ServerId>());
        var connections = snapshot.Connections
            .Where(connection =>
                servers.ContainsKey(connection.FirstServerId) &&
                servers.ContainsKey(connection.SecondServerId))
            .ToArray();

        foreach (var connection in connections)
        {
            neighbors[connection.FirstServerId].Add(connection.SecondServerId);
            neighbors[connection.SecondServerId].Add(connection.FirstServerId);
        }

        foreach (var adjacent in neighbors.Values)
            adjacent.Sort((left, right) =>
                StringComparer.Ordinal.Compare(servers[left].Hostname, servers[right].Hostname));

        var layers = CalculateLayers(snapshot.HomeServerId, neighbors);
        var disconnectedLayer = layers.Values.Max() + 1;

        foreach (var server in snapshot.Servers
                     .Where(server => !layers.ContainsKey(server.Id))
                     .OrderBy(server => server.Hostname, StringComparer.Ordinal))
        {
            layers[server.Id] = disconnectedLayer;
        }

        var orderedServers = snapshot.Servers
            .OrderBy(server => server.Id == snapshot.HomeServerId ? 0 : 1)
            .ThenBy(server => server.Hostname, StringComparer.Ordinal)
            .ToArray();

        var positions = CreateInitialPositions(orderedServers, layers, snapshot);

        for (var iteration = 0; iteration < Iterations; iteration++)
        {
            ApplyForces(positions, connections, layers, snapshot.HomeServerId, iteration);
            ResolveOverlaps(positions, snapshot.HomeServerId);
        }

        SnapToGrid(positions);
        ResolveOverlaps(positions, snapshot.HomeServerId);

        return CreateLayout(positions, layers, connections, snapshot);
    }

    private static Dictionary<ServerId, int> CalculateLayers(
        ServerId homeId,
        Dictionary<ServerId, List<ServerId>> neighbors)
    {
        var layers = new Dictionary<ServerId, int> { [homeId] = 0 };
        var pending = new Queue<ServerId>();
        pending.Enqueue(homeId);

        while (pending.TryDequeue(out var current))
        {
            foreach (var neighbor in neighbors[current])
            {
                if (layers.ContainsKey(neighbor))
                    continue;

                layers[neighbor] = layers[current] + 1;
                pending.Enqueue(neighbor);
            }
        }

        return layers;
    }

    private static Dictionary<ServerId, Position> CreateInitialPositions(
        IReadOnlyList<DiscoveredNetworkServer> servers,
        IReadOnlyDictionary<ServerId, int> layers,
        DiscoveredNetworkSnapshot snapshot)
    {
        var positions = new Dictionary<ServerId, Position>();
        var nonHome = servers.Where(server => server.Id != snapshot.HomeServerId).ToArray();

        positions[snapshot.HomeServerId] = new Position(
            snapshot.HomeServerId,
            GetLabel(servers.Single(server => server.Id == snapshot.HomeServerId), snapshot).Length,
            0,
            0);

        for (var index = 0; index < nonHome.Length; index++)
        {
            var server = nonHome[index];
            var angle = -Math.PI / 2 + (2 * Math.PI * index / Math.Max(1, nonHome.Length));
            var radius = InitialRadius + LayerSpacing * Math.Max(0, layers[server.Id] - 1);

            positions[server.Id] = new Position(
                server.Id,
                GetLabel(server, snapshot).Length,
                Math.Cos(angle) * radius,
                Math.Sin(angle) * radius);
        }

        return positions;
    }

    private static void ApplyForces(
        Dictionary<ServerId, Position> positions,
        IReadOnlyList<DiscoveredNetworkConnection> connections,
        IReadOnlyDictionary<ServerId, int> layers,
        ServerId homeId,
        int iteration)
    {
        var forces = positions.Keys.ToDictionary(id => id, _ => new Vector());

        // All servers repel one another. The home server is pinned, so it only
        // participates as a fixed obstacle rather than drifting with the graph.
        var ids = positions.Keys.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();
        for (var i = 0; i < ids.Length; i++)
        {
            for (var j = i + 1; j < ids.Length; j++)
            {
                var first = positions[ids[i]];
                var second = positions[ids[j]];
                var delta = new Vector(first.X - second.X, first.Y - second.Y);
                var distance = Math.Max(1, delta.Length);
                var magnitude = RepulsionStrength / (distance * distance);
                var force = delta.Normalized() * magnitude;

                if (first.Id != homeId)
                    forces[first.Id] += force;
                if (second.Id != homeId)
                    forces[second.Id] -= force;
            }
        }

        // Connected servers are pulled toward a short preferred edge length.
        foreach (var connection in connections)
        {
            var first = positions[connection.FirstServerId];
            var second = positions[connection.SecondServerId];
            var delta = new Vector(second.X - first.X, second.Y - first.Y);
            var distance = Math.Max(1, delta.Length);
            var targetDistance = 10 + (first.Width + second.Width) / 2.0;
            var magnitude = AttractionStrength * (distance - targetDistance);
            var force = delta.Normalized() * magnitude;

            if (first.Id != homeId)
                forces[first.Id] += force;
            if (second.Id != homeId)
                forces[second.Id] -= force;
        }

        // A weak radial force preserves the visual idea that the home server is
        // the centre of the discovered web without imposing fixed rings.
        foreach (var position in positions.Values)
        {
            if (position.Id == homeId)
                continue;

            var distance = Math.Max(1, Math.Sqrt(position.X * position.X + position.Y * position.Y));
            var targetRadius = InitialRadius + LayerSpacing * Math.Max(0, layers[position.Id] - 1);
            var magnitude = RadialStrength * (distance - targetRadius);
            var force = new Vector(position.X / distance, position.Y / distance) * -magnitude;
            forces[position.Id] += force;
        }

        var cooling = Math.Max(0.08, 1.0 - (double)iteration / Iterations);
        foreach (var position in positions.Values)
        {
            if (position.Id == homeId)
                continue;

            var force = forces[position.Id];
            var step = new Vector(
                Math.Clamp(force.X * cooling, -MaximumStep, MaximumStep),
                Math.Clamp(force.Y * cooling, -MaximumStep, MaximumStep));

            position.X += step.X;
            position.Y += step.Y;
        }
    }

    private static void ResolveOverlaps(
        Dictionary<ServerId, Position> positions,
        ServerId homeId)
    {
        var ids = positions.Keys.OrderBy(id => id.ToString(), StringComparer.Ordinal).ToArray();

        for (var pass = 0; pass < 3; pass++)
        {
            for (var i = 0; i < ids.Length; i++)
            {
                for (var j = i + 1; j < ids.Length; j++)
                {
                    var first = positions[ids[i]];
                    var second = positions[ids[j]];

                    var horizontal = (first.Width + second.Width) / 2.0 + NodeGap;
                    var vertical = 1.0 + NodeGap;
                    var dx = second.X - first.X;
                    var dy = second.Y - first.Y;

                    if (Math.Abs(dx) >= horizontal || Math.Abs(dy) >= vertical)
                        continue;

                    var pushX = horizontal - Math.Abs(dx);
                    var pushY = vertical - Math.Abs(dy);

                    if (pushX <= pushY)
                    {
                        var direction = dx >= 0 ? 1 : -1;
                        if (first.Id == homeId)
                            second.X += direction * pushX;
                        else if (second.Id == homeId)
                            first.X -= direction * pushX;
                        else
                        {
                            first.X -= direction * pushX / 2;
                            second.X += direction * pushX / 2;
                        }
                    }
                    else
                    {
                        var direction = dy >= 0 ? 1 : -1;
                        if (first.Id == homeId)
                            second.Y += direction * pushY;
                        else if (second.Id == homeId)
                            first.Y -= direction * pushY;
                        else
                        {
                            first.Y -= direction * pushY / 2;
                            second.Y += direction * pushY / 2;
                        }
                    }
                }
            }
        }
    }

    private static void SnapToGrid(Dictionary<ServerId, Position> positions)
    {
        foreach (var position in positions.Values)
        {
            position.X = Math.Round(position.X);
            position.Y = Math.Round(position.Y);
        }
    }

    private static NetworkMapLayout CreateLayout(
        Dictionary<ServerId, Position> positions,
        IReadOnlyDictionary<ServerId, int> layers,
        IReadOnlyList<DiscoveredNetworkConnection> connections,
        DiscoveredNetworkSnapshot snapshot)
    {
        var home = positions[snapshot.HomeServerId];
        var homeCenterX = home.X;
        var minLeftRelative = positions.Values.Min(position => position.X - position.Width / 2.0 - homeCenterX);
        var maxRightRelative = positions.Values.Max(position => position.X + position.Width / 2.0 - homeCenterX);
        var minYRelative = positions.Values.Min(position => position.Y - home.Y);
        var maxYRelative = positions.Values.Max(position => position.Y - home.Y);

        // Choose dimensions around the pinned home position rather than deriving
        // them independently from the graph bounds. Matching the width parity to
        // the home label width lets the integer grid place its centre exactly at
        // the canvas centre.
        var width = (int)Math.Ceiling(2 * (CanvasMargin + Math.Max(-minLeftRelative, maxRightRelative)));
        width = Math.Max(width, home.Width + CanvasMargin * 2);
        if ((width & 1) != (home.Width & 1))
            width++;

        // The home node occupies one terminal row, so an odd height puts its
        // row exactly on the vertical centre of the canvas.
        var height = (int)Math.Ceiling(2 * (CanvasMargin + Math.Max(-minYRelative, maxYRelative))) + 1;
        height = Math.Max(height, CanvasMargin * 2 + 1);
        if ((height & 1) == 0)
            height++;

        var targetHomeLeft = (width - home.Width) / 2;
        var targetHomeY = height / 2;
        var offsetX = targetHomeLeft - (home.X - home.Width / 2.0);
        var offsetY = targetHomeY - home.Y;

        var nodes = positions.Values
            .Select(position =>
            {
                var server = snapshot.Servers.Single(server => server.Id == position.Id);
                return new NetworkMapNode(
                    position.Id,
                    server.Hostname,
                    server.Type,
                    position.Id == snapshot.HomeServerId,
                    position.Id == snapshot.CurrentServerId,
                    layers[position.Id],
                    (int)Math.Round(position.X + offsetX - position.Width / 2.0),
                    (int)Math.Round(position.Y + offsetY),
                    position.Width);
            })
            .OrderBy(node => node.Hostname, StringComparer.Ordinal)
            .ToArray();

        return new NetworkMapLayout(nodes, connections, width, height);
    }
    internal static string GetLabel(DiscoveredNetworkServer server, DiscoveredNetworkSnapshot snapshot)
    {
        var marker = server.Id == snapshot.CurrentServerId ? ">" : " ";
        var type = server.Type switch
        {
            NetworkServerType.Home => "H",
            NetworkServerType.Cloud => "C",
            _ => "S"
        };
        return $"[{marker}{type}] {server.Hostname}";
    }

    private sealed class Position(ServerId id, int width, double x, double y)
    {
        public ServerId Id { get; } = id;
        public int Width { get; } = width;
        public double X { get; set; } = x;
        public double Y { get; set; } = y;
    }

    private readonly record struct Vector(double X, double Y)
    {
        public double Length => Math.Sqrt(X * X + Y * Y);

        public Vector Normalized()
        {
            var length = Length;
            return length <= 0.0001 ? new Vector(1, 0) : new Vector(X / length, Y / length);
        }

        public static Vector operator +(Vector left, Vector right)
            => new(left.X + right.X, left.Y + right.Y);

        public static Vector operator -(Vector left, Vector right)
            => new(left.X - right.X, left.Y - right.Y);

        public static Vector operator *(Vector value, double scalar)
            => new(value.X * scalar, value.Y * scalar);
    }
}
