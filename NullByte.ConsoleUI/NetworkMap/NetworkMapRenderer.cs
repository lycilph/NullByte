using System.Text;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>Renders the discovered network as a compact orthogonal ASCII graph.</summary>
public static class NetworkMapRenderer
{
    private static readonly (int X, int Y)[] Directions =
        [(1, 0), (0, 1), (-1, 0), (0, -1)];

    public static IReadOnlyList<string> Render(NetworkMapLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Nodes.Count == 0)
            return [];

        var nodes = layout.Nodes.ToDictionary(node => node.Id);
        const int margin = 4;
        var minX = layout.Nodes.Min(node => node.X) - margin;
        var minY = layout.Nodes.Min(node => node.Y) - margin;
        var maxX = layout.Nodes.Max(node => node.X + node.Width) + margin;
        var maxY = layout.Nodes.Max(node => node.Y) + margin;
        var width = maxX - minX + 1;
        var height = maxY - minY + 1;
        var canvas = new char[height, width];

        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                canvas[y, x] = ' ';

        var blocked = new bool[height, width];
        foreach (var node in layout.Nodes)
        {
            var x = node.X - minX;
            var y = node.Y - minY;
            for (var offset = 0; offset < node.Width; offset++)
                blocked[y, x + offset] = true;
        }

        foreach (var connection in layout.Connections
                     .OrderBy(connection => nodes[connection.FirstServerId].Hostname, StringComparer.Ordinal)
                     .ThenBy(connection => nodes[connection.SecondServerId].Hostname, StringComparer.Ordinal))
        {
            if (!nodes.TryGetValue(connection.FirstServerId, out var first) ||
                !nodes.TryGetValue(connection.SecondServerId, out var second))
                continue;

            var route = FindRoute(first, second, blocked, width, height, minX, minY);
            DrawRoute(canvas, route);
        }

        foreach (var node in layout.Nodes)
            DrawText(canvas, node.X - minX, node.Y - minY, FormatLabel(node));

        var lines = new List<string>(height);
        for (var row = 0; row < height; row++)
        {
            var line = new StringBuilder(width);
            for (var column = 0; column < width; column++)
                line.Append(canvas[row, column]);
            lines.Add(line.ToString().TrimEnd());
        }

        while (lines.Count > 0 && lines[^1].Length == 0)
            lines.RemoveAt(lines.Count - 1);
        return lines;
    }

    private static List<(int X, int Y)> FindRoute(
        NetworkMapNode first,
        NetworkMapNode second,
        bool[,] blocked,
        int width,
        int height,
        int minX,
        int minY)
    {
        var starts = GetBoundary(first, minX, minY)
            .Where(point => IsAvailable(point, blocked, width, height))
            .ToArray();
        var goals = GetBoundary(second, minX, minY)
            .Where(point => IsAvailable(point, blocked, width, height))
            .ToHashSet();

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
                if (!IsAvailable(next, blocked, width, height) || previous.ContainsKey(next))
                    continue;

                previous[next] = current;
                queue.Enqueue(next);
            }
        }

        if (reached is null)
            return [];

        var route = new List<(int X, int Y)>();
        var cursor = reached.Value;
        while (true)
        {
            route.Add(cursor);
            if (previous[cursor] is not { } parent)
                break;
            cursor = parent;
        }

        route.Reverse();
        return route;
    }

    private static IEnumerable<(int X, int Y)> GetBoundary(NetworkMapNode node, int minX, int minY)
    {
        var left = node.X - minX;
        var right = left + node.Width - 1;
        var top = node.Y - minY;
        var middle = left + node.Width / 2;
        yield return (left - 1, top);
        yield return (right + 1, top);
        yield return (middle, top - 1);
        yield return (middle, top + 1);
    }

    private static bool IsAvailable(
        (int X, int Y) point,
        bool[,] blocked,
        int width,
        int height)
        => point.X >= 0 && point.X < width &&
           point.Y >= 0 && point.Y < height &&
           !blocked[point.Y, point.X];

    private static void DrawRoute(char[,] canvas, IReadOnlyList<(int X, int Y)> route)
    {
        for (var index = 0; index < route.Count; index++)
        {
            var point = route[index];
            var previous = index > 0 ? route[index - 1] : point;
            var next = index < route.Count - 1 ? route[index + 1] : point;
            var horizontal = previous.Y == next.Y;
            var vertical = previous.X == next.X;
            var glyph = horizontal ? '-' : vertical ? '|' : '+';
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
        for (var index = 0; index < text.Length; index++)
            if (y >= 0 && y < canvas.GetLength(0) && x + index >= 0 && x + index < canvas.GetLength(1))
                canvas[y, x + index] = text[index];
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
