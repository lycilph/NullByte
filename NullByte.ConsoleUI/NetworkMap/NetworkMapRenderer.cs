using System.Text;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>Renders the discovered network as a compact orthogonal ASCII graph.</summary>
public static class NetworkMapRenderer
{
    private static readonly (int X, int Y)[] Directions = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    public static IReadOnlyList<string> Render(NetworkMapLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Nodes.Count == 0)
            return [];

        var nodes = layout.Nodes.ToDictionary(node => node.Id);
        const int margin = 8;
        var minX = layout.Nodes.Min(node => node.X) - margin;
        var minY = layout.Nodes.Min(node => node.Y) - margin;
        var maxX = layout.Nodes.Max(node => node.X + node.Width) + margin;
        var maxY = layout.Nodes.Max(node => node.Y) + margin;
        var width = maxX - minX + 1;
        var height = maxY - minY + 1;
        var canvas = new char[height, width];
        var blocked = new bool[height, width];
        var reserved = new bool[height, width];

        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            canvas[y, x] = ' ';

        foreach (var node in layout.Nodes)
        {
            var x = node.X - minX;
            var y = node.Y - minY;
            for (var offset = 0; offset < node.Width; offset++)
                blocked[y, x + offset] = true;
        }

        var treeEdges = (layout.TreeConnections ?? []).ToHashSet();
        var orderedEdges = layout.Connections
            .Where(edge => nodes.ContainsKey(edge.FirstServerId) && nodes.ContainsKey(edge.SecondServerId))
            .OrderBy(edge => treeEdges.Contains(edge) || treeEdges.Contains(
                new DiscoveredNetworkConnection(edge.SecondServerId, edge.FirstServerId)) ? 0 : 1)
            .ThenBy(edge => ManhattanDistance(nodes[edge.FirstServerId], nodes[edge.SecondServerId]))
            .ThenBy(edge => nodes[edge.FirstServerId].Hostname, StringComparer.Ordinal)
            .ThenBy(edge => nodes[edge.SecondServerId].Hostname, StringComparer.Ordinal)
            .ToArray();

        var crossLinkLane = 0;
        foreach (var edge in orderedEdges)
        {
            var isTree = treeEdges.Contains(edge) || treeEdges.Contains(
                new DiscoveredNetworkConnection(edge.SecondServerId, edge.FirstServerId));
            var route = isTree
                ? FindRoute(nodes[edge.FirstServerId], nodes[edge.SecondServerId],
                    blocked, reserved, width, height, minX, minY, true)
                : FindOuterRoute(nodes[edge.FirstServerId], nodes[edge.SecondServerId],
                    blocked, reserved, width, height, minX, minY, crossLinkLane++);
            if (route.Count == 0)
                route = FindRoute(nodes[edge.FirstServerId], nodes[edge.SecondServerId],
                    blocked, reserved, width, height, minX, minY, false);
            if (route.Count == 0)
                continue;

            DrawRoute(canvas, route);
            foreach (var point in route)
                reserved[point.Y, point.X] = true;
        }

        foreach (var node in layout.Nodes)
            DrawText(canvas, node.X - minX, node.Y - minY, FormatLabel(node));

        var lines = new List<string>(height);
        for (var y = 0; y < height; y++)
        {
            var line = new StringBuilder(width);
            for (var x = 0; x < width; x++)
                line.Append(canvas[y, x]);
            lines.Add(line.ToString().TrimEnd());
        }
        while (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    private static int ManhattanDistance(NetworkMapNode a, NetworkMapNode b)
        => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);

    private static List<(int X, int Y)> FindOuterRoute(
        NetworkMapNode first, NetworkMapNode second, bool[,] blocked, bool[,] reserved,
        int width, int height, int minX, int minY, int lane)
    {
        var startX = Math.Clamp(first.X + first.Width / 2 - minX, 0, width - 1);
        var endX = Math.Clamp(second.X + second.Width / 2 - minX, 0, width - 1);
        var top = Math.Max(1, Math.Min(first.Y, second.Y) - minY - 2 - lane * 2);
        var bottom = Math.Min(height - 2, Math.Max(first.Y, second.Y) - minY + 2 + lane * 2);
        var targetY = lane % 2 == 0 ? top : bottom;
        var startY = Math.Clamp(first.Y - minY - 1, 0, height - 1);
        var endY = Math.Clamp(second.Y - minY - 1, 0, height - 1);
        var route = new List<(int X, int Y)> { (startX, startY) };
        AddVertical(route, startX, startY, targetY);
        AddHorizontal(route, startX, endX, targetY);
        AddVertical(route, endX, targetY, endY);
        return route.Where(point => point.X >= 0 && point.X < width && point.Y >= 0 && point.Y < height &&
                                    !blocked[point.Y, point.X]).ToList();
    }

    private static void AddVertical(List<(int X, int Y)> route, int x, int from, int to)
    {
        var step = from <= to ? 1 : -1;
        for (var y = from + step; step > 0 ? y <= to : y >= to; y += step)
            route.Add((x, y));
    }

    private static void AddHorizontal(List<(int X, int Y)> route, int from, int to, int y)
    {
        var step = from <= to ? 1 : -1;
        for (var x = from + step; step > 0 ? x <= to : x >= to; x += step)
            route.Add((x, y));
    }

    private static List<(int X, int Y)> FindRoute(
        NetworkMapNode first, NetworkMapNode second, bool[,] blocked, bool[,] reserved,
        int width, int height, int minX, int minY, bool avoidReserved)
    {
        var starts = Boundary(first, minX, minY)
            .Where(point => Available(point, blocked, reserved, width, height, avoidReserved)).ToArray();
        var goals = Boundary(second, minX, minY)
            .Where(point => Available(point, blocked, reserved, width, height, avoidReserved)).ToHashSet();
        var queue = new Queue<(int X, int Y)>();
        var previous = new Dictionary<(int X, int Y), (int X, int Y)?>();
        foreach (var start in starts)
        {
            queue.Enqueue(start);
            previous[start] = null;
        }

        (int X, int Y)? reached = null;
        while (queue.TryDequeue(out var current))
        {
            if (goals.Contains(current))
            {
                reached = current;
                break;
            }
            foreach (var direction in Directions)
            {
                var next = (current.X + direction.X, current.Y + direction.Y);
                if (!Available(next, blocked, reserved, width, height, avoidReserved) ||
                    previous.ContainsKey(next))
                    continue;
                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        if (reached is null)
            return [];
        var path = new List<(int X, int Y)>();
        var cursor = reached.Value;
        while (true)
        {
            path.Add(cursor);
            if (previous[cursor] is not { } parent)
                break;
            cursor = parent;
        }
        path.Reverse();
        return path;
    }

    private static IEnumerable<(int X, int Y)> Boundary(NetworkMapNode node, int minX, int minY)
    {
        var left = node.X - minX;
        var right = left + node.Width - 1;
        var top = node.Y - minY;
        for (var x = left; x <= right; x++)
        {
            yield return (x, top - 1);
            yield return (x, top + 1);
        }
        yield return (left - 1, top);
        yield return (right + 1, top);
    }

    private static bool Available(
        (int X, int Y) point, bool[,] blocked, bool[,] reserved,
        int width, int height, bool avoidReserved)
        => point.X >= 0 && point.X < width && point.Y >= 0 && point.Y < height &&
           !blocked[point.Y, point.X] && (!avoidReserved || !reserved[point.Y, point.X]);

    private static void DrawRoute(char[,] canvas, IReadOnlyList<(int X, int Y)> route)
    {
        for (var i = 0; i < route.Count; i++)
        {
            var point = route[i];
            var previous = i > 0 ? route[i - 1] : point;
            var next = i < route.Count - 1 ? route[i + 1] : point;
            var glyph = previous.Y == next.Y ? '-' : previous.X == next.X ? '|' : '+';
            Put(canvas, point.X, point.Y, glyph);
        }
    }

    private static string FormatLabel(NetworkMapNode node)
    {
        var marker = node.IsCurrent ? ">" : " ";
        var type = node.Type switch
        {
            NetworkServerType.Home => "H",
            NetworkServerType.Cloud => "C",
            _ => "S"
        };
        return $"[{marker}{type}] {node.Hostname}";
    }

    private static void DrawText(char[,] canvas, int x, int y, string text)
    {
        for (var i = 0; i < text.Length; i++)
            if (y >= 0 && y < canvas.GetLength(0) && x + i >= 0 && x + i < canvas.GetLength(1))
                canvas[y, x + i] = text[i];
    }

    private static void Put(char[,] canvas, int x, int y, char value)
    {
        if (y < 0 || y >= canvas.GetLength(0) || x < 0 || x >= canvas.GetLength(1))
            return;
        var existing = canvas[y, x];
        if (existing == ' ')
            canvas[y, x] = value;
        else if (existing != value)
            canvas[y, x] = '+';
    }
}
