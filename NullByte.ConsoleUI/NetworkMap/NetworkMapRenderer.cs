using System.Text;
using NullByte.Core.Domain;

namespace NullByte.ConsoleUI.NetworkMap;

/// <summary>
/// Renders a network map as plain ASCII text.
/// </summary>
public static class NetworkMapRenderer
{
    public static IReadOnlyList<string> Render(NetworkMapLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Nodes.Count == 0)
            return [];

        var nodes = layout.Nodes.ToDictionary(node => node.Id);
        var maxNodeWidth = layout.Nodes.Max(node => node.Width);
        var canvasWidth = layout.Width + maxNodeWidth + 4;
        var canvasHeight = Math.Max(layout.Height + 2, layout.Nodes.Max(node => node.Y) + 3);
        var canvas = new char[canvasHeight, canvasWidth];

        foreach (var connection in layout.Connections)
        {
            if (!nodes.TryGetValue(connection.FirstServerId, out var first) ||
                !nodes.TryGetValue(connection.SecondServerId, out var second))
                continue;

            DrawConnection(canvas, first, second, maxNodeWidth);
        }

        foreach (var node in layout.Nodes)
            DrawText(canvas, node.X, node.Y, FormatLabel(node));

        var lines = new List<string>(canvasHeight);
        for (var row = 0; row < canvasHeight; row++)
        {
            var line = new StringBuilder(canvasWidth);
            for (var column = 0; column < canvasWidth; column++)
                line.Append(canvas[row, column]);

            lines.Add(line.ToString().TrimEnd());
        }

        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1]))
            lines.RemoveAt(lines.Count - 1);

        return lines;
    }

    private static string FormatLabel(NetworkMapNode node)
    {
        var marker = node.IsCurrent ? ">" : " ";
        var type = node.Type switch
        {
            NullByte.Core.Services.NetworkServerType.Home => "H",
            NullByte.Core.Services.NetworkServerType.Cloud => "C",
            _ => "S"
        };

        return $"[{marker}{type}] {node.Hostname}";
    }

    private static void DrawConnection(char[,] canvas, NetworkMapNode first, NetworkMapNode second, int maxNodeWidth)
    {
        if (first.X != second.X)
        {
            var left = first.X < second.X ? first : second;
            var right = first.X < second.X ? second : first;
            var startX = left.X + left.Width;
            var endX = right.X - 1;
            var channelX = startX + Math.Max(1, (endX - startX) / 2);

            DrawHorizontal(canvas, startX, channelX, left.Y);
            DrawVertical(canvas, channelX, left.Y, right.Y);
            DrawHorizontal(canvas, channelX, endX, right.Y);
            return;
        }

        // Same-layer connections use an outer channel to avoid running through server labels.
        var channelXForLayer = first.X + maxNodeWidth + 2;
        DrawHorizontal(canvas, first.X + first.Width, channelXForLayer, first.Y);
        DrawVertical(canvas, channelXForLayer, first.Y, second.Y);
        DrawHorizontal(canvas, second.X + second.Width, channelXForLayer, second.Y);
    }

    private static void DrawHorizontal(char[,] canvas, int startX, int endX, int y)
    {
        for (var x = Math.Min(startX, endX); x <= Math.Max(startX, endX); x++)
            Put(canvas, x, y, '-');
    }

    private static void DrawVertical(char[,] canvas, int x, int startY, int endY)
    {
        for (var y = Math.Min(startY, endY); y <= Math.Max(startY, endY); y++)
            Put(canvas, x, y, '|');
    }

    private static void DrawText(char[,] canvas, int x, int y, string text)
    {
        for (var index = 0; index < text.Length; index++)
            Put(canvas, x + index, y, text[index], overwrite: true);
    }

    private static void Put(char[,] canvas, int x, int y, char value, bool overwrite = false)
    {
        if (y < 0 || y >= canvas.GetLength(0) || x < 0 || x >= canvas.GetLength(1))
            return;

        var existing = canvas[y, x];
        if (overwrite || existing == '\0' || existing == ' ')
        {
            canvas[y, x] = value;
            return;
        }

        if ((existing == '-' && value == '|') || (existing == '|' && value == '-'))
            canvas[y, x] = '+';
    }
}
