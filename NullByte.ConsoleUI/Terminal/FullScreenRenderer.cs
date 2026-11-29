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
        int? horizontalOffset = null,
        int? verticalOffset = null)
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

        var (left, top) = GetOffsets(view, width, height, horizontalOffset, verticalOffset);

        for (var row = 0; row < contentHeight && top + row < view.Lines.Count; row++)
            rows[row + 1] = Clip(view.Lines[top + row], left, width);

        return rows;
    }

    public static (int Horizontal, int Vertical) GetOffsets(
        FullScreenView view,
        int width,
        int height,
        int? horizontalOffset = null,
        int? verticalOffset = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        var contentHeight = Math.Max(0, height - 2);
        var maxVerticalOffset = Math.Max(0, view.Lines.Count - contentHeight);
        var maxHorizontalOffset = view.Lines.Count == 0
            ? 0
            : Math.Max(0, view.Lines.Max(line => line.Length) - width);
        var requestedTop = verticalOffset ?? (view.FocusY is { } focusY ? focusY - contentHeight / 2 : 0);
        var requestedLeft = horizontalOffset ?? (view.FocusX is { } focusX ? focusX - width / 2 : 0);
        return (
            Math.Clamp(requestedLeft, 0, maxHorizontalOffset),
            Math.Clamp(requestedTop, 0, maxVerticalOffset));
    }

    private static string Clip(string text, int offset, int width)
    {
        if (offset >= text.Length)
            return string.Empty;

        var length = Math.Min(width, text.Length - offset);
        return text.Substring(offset, length);
    }
}
