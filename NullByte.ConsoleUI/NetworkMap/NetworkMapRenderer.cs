using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>Renders network edges using orthogonal A* routing and direction bitmasks.</summary>
public static class NetworkMapRenderer
{
    private const int North = 1;
    private const int East = 2;
    private const int South = 4;
    private const int West = 8;
    private const int BoxHeight = 3;
    private const int RouteMargin = 2;
    private const double BendPenalty = 5.0;
    private const double StartBendPenalty = 10.0;

    private static readonly (int X, int Y, int Bit)[] Directions =
    [
        (0, -1, North), (1, 0, East), (0, 1, South), (-1, 0, West)
    ];

    private readonly record struct Point(int X, int Y);
    private readonly record struct SearchState(int X, int Y, int Direction);
    private sealed record Port(Point Anchor, Point Cell, int OutwardDirection, string Id);
    private sealed record RouteEdge(DiscoveredNetworkConnection Connection, Port Start, Port Goal, string EdgeKey);

    public static IReadOnlyList<string> Render(NetworkMapLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Nodes.Count == 0)
            return [];

        var nodes = layout.Nodes.ToDictionary(node => node.Id);
        var minX = Math.Min(0, layout.Nodes.Min(node => node.X) - RouteMargin);
        var minY = Math.Min(0, layout.Nodes.Min(node => node.Y) - RouteMargin);
        var maxX = layout.Nodes.Max(node => node.X + node.Width) + RouteMargin;
        var maxY = layout.Nodes.Max(node => node.Y + BoxHeight) + RouteMargin;
        var extra = Math.Max(8, layout.Connections.Count * 2 + 4);
        var width = maxX - minX + extra;
        var height = maxY - minY + extra;
        var boxMask = new bool[height, width];
        var wireMask = new int[height, width];
        var wirePorts = new HashSet<string>?[height, width];

        foreach (var node in layout.Nodes)
        {
            var left = node.X - minX;
            var top = node.Y - minY;
            for (var y = top; y < top + BoxHeight; y++)
                for (var x = left; x < left + node.Width; x++)
                    boxMask[y, x] = true;
        }

        var routeEdges = layout.Connections
            .Where(edge => nodes.ContainsKey(edge.FirstServerId) &&
                           nodes.ContainsKey(edge.SecondServerId) &&
                           edge.FirstServerId != edge.SecondServerId)
            .Select(edge => CreateRouteEdge(edge, nodes, minX, minY))
            .OrderBy(edge => GridDistance(nodes[edge.Connection.FirstServerId],
                nodes[edge.Connection.SecondServerId]))
            .ThenBy(edge => edge.EdgeKey, StringComparer.Ordinal)
            .ToArray();

        foreach (var edge in routeEdges)
        {
            var path = FindPath(edge, boxMask, wireMask, wirePorts, width, height);
            if (path.Count == 0)
                continue;
            StampPath(edge, path, wireMask, wirePorts);
        }

        var grid = new char[height, width];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                grid[y, x] = boxMask[y, x] ? ' ' : Glyph(wireMask[y, x]);

        foreach (var node in layout.Nodes)
            DrawBox(grid, node.X - minX, node.Y - minY, node.Width, FormatLabel(node));

        var lines = new List<string>(height);
        for (var y = 0; y < height; y++)
        {
            var line = new string(Enumerable.Range(0, width).Select(x => grid[y, x]).ToArray()).TrimEnd();
            lines.Add(line);
        }
        while (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    private static RouteEdge CreateRouteEdge(
        DiscoveredNetworkConnection edge,
        IReadOnlyDictionary<NullByte.Core.Domain.ServerId, NetworkMapNode> nodes,
        int minX,
        int minY)
    {
        var first = nodes[edge.FirstServerId];
        var second = nodes[edge.SecondServerId];
        Port start;
        Port goal;

        if (first.Layer == second.Layer)
        {
            var upper = first.Track <= second.Track ? first : second;
            var lower = first.Track <= second.Track ? second : first;
            start = MakePort(upper, "S", South, upper.Width / 2, BoxHeight - 1, minX, minY);
            goal = MakePort(lower, "N", North, lower.Width / 2, 0, minX, minY);
        }
        else
        {
            var left = first.Layer < second.Layer ? first : second;
            var right = first.Layer < second.Layer ? second : first;
            start = MakePort(left, "E", East, left.Width - 1, 1, minX, minY);
            goal = MakePort(right, "W", West, 0, 1, minX, minY);
        }

        var edgeKey = string.CompareOrdinal(edge.FirstServerId.ToString(), edge.SecondServerId.ToString()) <= 0
            ? $"{edge.FirstServerId}|{edge.SecondServerId}"
            : $"{edge.SecondServerId}|{edge.FirstServerId}";
        return new RouteEdge(edge, start, goal, edgeKey);
    }

    private static Port MakePort(
        NetworkMapNode node, string side, int direction, int offsetX, int offsetY, int minX, int minY)
    {
        var anchor = new Point(node.X - minX + offsetX, node.Y - minY + offsetY);
        var vector = Vector(direction);
        return new Port(anchor,
            new Point(anchor.X + vector.X, anchor.Y + vector.Y),
            direction, $"{node.Id}:{side}");
    }

    private static int GridDistance(NetworkMapNode first, NetworkMapNode second)
        => Math.Abs(first.Layer - second.Layer) + Math.Abs(first.Track - second.Track);

    private static List<Point> FindPath(
        RouteEdge edge,
        bool[,] boxMask,
        int[,] wireMask,
        HashSet<string>?[,] wirePorts,
        int width,
        int height)
    {
        var start = edge.Start.Cell;
        var goal = edge.Goal.Cell;
        if (!Inside(start, width, height) || !Inside(goal, width, height) ||
            boxMask[start.Y, start.X] || boxMask[goal.Y, goal.X])
            return [];

        var startDirection = DirectionIndex(edge.Start.OutwardDirection);
        var startState = new SearchState(start.X, start.Y, startDirection);
        var distances = new Dictionary<SearchState, double> { [startState] = 0 };
        var previous = new Dictionary<SearchState, SearchState>();
        var queue = new PriorityQueue<SearchState, (double Score, int Sequence)>();
        var sequence = 0;
        queue.Enqueue(startState, (Heuristic(start, goal), sequence++));
        SearchState? reached = null;

        while (queue.TryDequeue(out var current, out _))
        {
            var currentPoint = new Point(current.X, current.Y);
            if (currentPoint == goal)
            {
                reached = current;
                break;
            }

            var currentCost = distances[current];
            for (var direction = 0; direction < Directions.Length; direction++)
            {
                if ((direction + 2) % 4 == current.Direction && currentPoint != start)
                    continue;

                var vector = Directions[direction];
                var next = new Point(current.X + vector.X, current.Y + vector.Y);
                if (!Inside(next, width, height) || boxMask[next.Y, next.X])
                    continue;

                var stepCost = 1.0;
                if (direction != current.Direction)
                {
                    stepCost += BendPenalty;
                    if (currentPoint == start)
                        stepCost += StartBendPenalty;
                }

                var existingMask = wireMask[next.Y, next.X];
                if (existingMask != 0)
                {
                    var owners = wirePorts[next.Y, next.X];
                    var sharesPort = owners is not null &&
                        (owners.Contains(edge.Start.Id) || owners.Contains(edge.Goal.Id));
                    if (sharesPort)
                        stepCost += 0.2;
                    else
                    {
                        var isHorizontal = direction is 1 or 3;
                        var hasHorizontal = (existingMask & (East | West)) != 0;
                        var hasVertical = (existingMask & (North | South)) != 0;
                        stepCost += (isHorizontal && hasHorizontal) || (!isHorizontal && hasVertical)
                            ? 120.0
                            : 22.0;
                    }
                }

                if (next != start && next != goal && NearBox(next, boxMask, width, height))
                    stepCost += 6.0;

                var nextState = new SearchState(next.X, next.Y, direction);
                var nextCost = currentCost + stepCost;
                if (distances.TryGetValue(nextState, out var known) && known <= nextCost)
                    continue;

                distances[nextState] = nextCost;
                previous[nextState] = current;
                queue.Enqueue(nextState, (nextCost + Heuristic(next, goal), sequence++));
            }
        }

        if (reached is null)
            return [];

        var path = new List<Point>();
        var cursor = reached.Value;
        while (true)
        {
            path.Add(new Point(cursor.X, cursor.Y));
            if (!previous.TryGetValue(cursor, out var parent))
                break;
            cursor = parent;
        }
        path.Reverse();
        return path;
    }

    private static void StampPath(
        RouteEdge edge,
        IReadOnlyList<Point> path,
        int[,] wireMask,
        HashSet<string>?[,] wirePorts)
    {
        AddBit(wireMask, path[0], Opposite(edge.Start.OutwardDirection));
        AddOwner(wirePorts, path[0], edge.Start.Id);
        AddBit(wireMask, path[^1], Opposite(edge.Goal.OutwardDirection));
        AddOwner(wirePorts, path[^1], edge.Goal.Id);

        for (var index = 0; index < path.Count - 1; index++)
        {
            var first = path[index];
            var second = path[index + 1];
            var direction = DirectionBetween(first, second);
            AddBit(wireMask, first, direction);
            AddBit(wireMask, second, Opposite(direction));

            var owner = index <= 1 ? edge.Start.Id :
                index >= path.Count - 3 ? edge.Goal.Id : edge.EdgeKey;
            AddOwner(wirePorts, first, owner);
            AddOwner(wirePorts, second, owner);
        }
    }

    private static bool NearBox(Point point, bool[,] boxMask, int width, int height)
    {
        for (var y = Math.Max(0, point.Y - 1); y <= Math.Min(height - 1, point.Y + 1); y++)
            for (var x = Math.Max(0, point.X - 1); x <= Math.Min(width - 1, point.X + 1); x++)
                if (boxMask[y, x])
                    return true;
        return false;
    }

    private static void DrawBox(char[,] grid, int x, int y, int width, string label)
    {
        grid[y, x] = '+';
        grid[y, x + width - 1] = '+';
        grid[y + 2, x] = '+';
        grid[y + 2, x + width - 1] = '+';
        for (var offset = 1; offset < width - 1; offset++)
        {
            grid[y, x + offset] = '-';
            grid[y + 2, x + offset] = '-';
        }

        grid[y + 1, x] = '|';
        grid[y + 1, x + width - 1] = '|';
        for (var index = 0; index < label.Length; index++)
            grid[y + 1, x + 2 + index] = label[index];
    }

    private static string FormatLabel(NetworkMapNode node)
    {
        var marker = node.IsCurrent ? "@" : node.IsHome ? "#" : " ";
        var type = node.Type switch
        {
            NetworkServerType.Home => "H",
            NetworkServerType.Cloud => "C",
            _ => "S"
        };
        return $"{marker}[{type}] {node.Hostname}";
    }

    private static char Glyph(int mask)
    {
        if (mask == 0)
            return ' ';
        if (mask == East || mask == West || mask == (East | West))
            return '-';
        if (mask == North || mask == South || mask == (North | South))
            return '|';
        return '+';
    }

    private static void AddBit(int[,] mask, Point point, int direction)
        => mask[point.Y, point.X] |= direction;

    private static void AddOwner(HashSet<string>?[,] owners, Point point, string owner)
    {
        owners[point.Y, point.X] ??= [];
        owners[point.Y, point.X]!.Add(owner);
    }

    private static int DirectionBetween(Point first, Point second)
    {
        if (second.X > first.X) return East;
        if (second.X < first.X) return West;
        if (second.Y > first.Y) return South;
        return North;
    }

    private static int Opposite(int direction)
        => direction switch
        {
            North => South,
            East => West,
            South => North,
            West => East,
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

    private static int DirectionIndex(int direction)
        => direction switch
        {
            North => 0,
            East => 1,
            South => 2,
            West => 3,
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

    private static (int X, int Y) Vector(int direction)
        => direction switch
        {
            North => (0, -1),
            East => (1, 0),
            South => (0, 1),
            West => (-1, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(direction))
        };

    private static int Heuristic(Point first, Point second)
        => Math.Abs(first.X - second.X) + Math.Abs(first.Y - second.Y);

    private static bool Inside(Point point, int width, int height)
        => point.X >= 0 && point.X < width && point.Y >= 0 && point.Y < height;
}
