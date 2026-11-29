namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// Clips full-screen content to a terminal viewport.
/// </summary>
public static class FullScreenRenderer
{
    public static IReadOnlyList<string> Render(
        FullScreenView view,
        int width,
        int height,
        int horizontalOffset = 0,
        int verticalOffset = 0)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (width <= 0 || height <= 0)
            return [];

        var rows = Enumerable.Repeat(string.Empty, height).ToArray();
        rows[0] = Clip(view.Title, 0, width);

        if (height > 1)
            rows[^1] = Clip(view.Footer, 0, width);

        var contentHeight = Math.Max(0, height - 2);
        if (contentHeight == 0 || view.Lines.Count == 0)
            return rows;

        var maxVerticalOffset = Math.Max(0, view.Lines.Count - contentHeight);
        var maxHorizontalOffset = Math.Max(0, view.Lines.Max(line => line.Length) - width);
        var top = Math.Clamp(verticalOffset, 0, maxVerticalOffset);
        var left = Math.Clamp(horizontalOffset, 0, maxHorizontalOffset);

        for (var row = 0; row < contentHeight && top + row < view.Lines.Count; row++)
            rows[row + 1] = Clip(view.Lines[top + row], left, width);

        return rows;
    }

    private static string Clip(string text, int offset, int width)
    {
        if (offset >= text.Length)
            return string.Empty;

        var length = Math.Min(width, text.Length - offset);
        return text.Substring(offset, length);
    }
}
