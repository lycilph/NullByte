using System.Text;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>Renders the discovered network as a home-centred ASCII graph.</summary>
public static class NetworkMapRenderer
{
    public static IReadOnlyList<string> Render(NetworkMapLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Nodes.Count == 0)
            return [];

        var nodes = layout.Nodes.ToDictionary(node => node.Id);
        const int margin = 3;
        var minX = Math.Min(0, layout.Nodes.Min(node => node.X) - margin);
        var minY = Math.Min(0, layout.Nodes.Min(node => node.Y) - margin);
        var maxX = layout.Nodes.Max(node => node.X + node.Width) + margin;
        var maxY = layout.Nodes.Max(node => node.Y) + margin;
        var width = maxX - minX + 1;
        var height = maxY - minY + 1;
        var canvas = new char[height, width];

        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                canvas[y, x] = ' ';

        foreach (var connection in layout.Connections)
        {
            if (!nodes.TryGetValue(connection.FirstServerId, out var first) ||
                !nodes.TryGetValue(connection.SecondServerId, out var second))
                continue;
            DrawConnection(canvas, first, second, minX, minY);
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

    private static void DrawConnection(char[,] canvas, NetworkMapNode first, NetworkMapNode second, int minX, int minY)
    {
        // Connect to the centre of each label. Labels are drawn afterwards and remain legible.
        var x0 = first.X + first.Width / 2 - minX;
        var y0 = first.Y - minY;
        var x1 = second.X + second.Width / 2 - minX;
        var y1 = second.Y - minY;

        var dx = Math.Abs(x1 - x0);
        var sx = x0 < x1 ? 1 : -1;
        var dy = -Math.Abs(y1 - y0);
        var sy = y0 < y1 ? 1 : -1;
        var error = dx + dy;

        while (true)
        {
            if (!(x0 == first.X + first.Width / 2 - minX && y0 == first.Y - minY) &&
                !(x0 == x1 && y0 == y1))
            {
                var glyph = dx == 0 ? '|' : dy == 0 ? '-' : (sx == sy ? '\\' : '/');
                Put(canvas, x0, y0, glyph);
            }

            if (x0 == x1 && y0 == y1)
                break;
            var twiceError = 2 * error;
            if (twiceError >= dy) { error += dy; x0 += sx; }
            if (twiceError <= dx) { error += dx; y0 += sy; }
        }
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
        else if ((existing == '-' && value == '|') || (existing == '|' && value == '-'))
            canvas[y, x] = '+';
    }
}
