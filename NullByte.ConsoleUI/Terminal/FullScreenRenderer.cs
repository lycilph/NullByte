namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// Lays out full-screen content within a terminal viewport.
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

        var displayLines = GetDisplayLines(view, width);
        var (left, top) = GetOffsets(view, width, height, horizontalOffset, verticalOffset);

        for (var row = 0; row < contentHeight && top + row < displayLines.Count; row++)
            rows[row + 1] = Clip(displayLines[top + row], left, width);

        return rows;
    }

    /// <summary>Returns the source lines laid out for this viewport, wrapping only when requested.</summary>
    public static IReadOnlyList<string> GetDisplayLines(FullScreenView view, int width)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (width <= 0)
            return [];

        return view.WrapLines
            ? view.Lines.SelectMany(line => Wrap(line, width)).ToArray()
            : view.Lines;
    }

    /// <summary>Maps a source-line index to its first displayed row after optional wrapping.</summary>
    public static int GetDisplayLineIndex(FullScreenView view, int width, int sourceLineIndex)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (sourceLineIndex <= 0 || !view.WrapLines)
            return Math.Max(0, sourceLineIndex);

        var displayIndex = 0;
        for (var index = 0; index < Math.Min(sourceLineIndex, view.Lines.Count); index++)
            displayIndex += Wrap(view.Lines[index], width).Count;

        return displayIndex;
    }

    public static (int Horizontal, int Vertical) GetOffsets(
        FullScreenView view,
        int width,
        int height,
        int? horizontalOffset = null,
        int? verticalOffset = null)
    {
        ArgumentNullException.ThrowIfNull(view);
        var displayLines = GetDisplayLines(view, width);
        var contentHeight = Math.Max(0, height - 2);
        var maxVerticalOffset = Math.Max(0, displayLines.Count - contentHeight);
        var maxHorizontalOffset = view.WrapLines || displayLines.Count == 0
            ? 0
            : Math.Max(0, displayLines.Max(line => line.Length) - width);
        var focusY = view.FocusY is { } sourceFocusY
            ? GetDisplayLineIndex(view, width, sourceFocusY)
            : (int?)null;
        var requestedTop = verticalOffset ?? (focusY is { } y ? y - contentHeight / 2 : 0);
        var requestedLeft = view.WrapLines
            ? 0
            : horizontalOffset ?? (view.FocusX is { } focusX ? focusX - width / 2 : 0);

        return (
            Math.Clamp(requestedLeft, 0, maxHorizontalOffset),
            Math.Clamp(requestedTop, 0, maxVerticalOffset));
    }

    private static IReadOnlyList<string> Wrap(string line, int width)
    {
        if (line.Length <= width)
            return [line];

        var result = new List<string>();
        var remaining = line;
        var continuationIndent = Math.Min(line.Length - line.TrimStart().Length + 2, Math.Max(0, width - 1));
        var indent = new string(' ', continuationIndent);
        var prefix = string.Empty;

        while (remaining.Length > width - prefix.Length)
        {
            var capacity = width - prefix.Length;
            var breakAt = remaining.LastIndexOf(' ', capacity - 1, capacity);

            // If a word ends exactly at the width boundary, consume the following space too.
            if (breakAt >= 0
                && breakAt < capacity - 1
                && remaining.Length > capacity
                && remaining[capacity] == ' ')
            {
                breakAt = capacity;
            }

            if (breakAt <= 0)
                breakAt = capacity;

            result.Add(prefix + remaining[..breakAt].TrimEnd());
            remaining = remaining[breakAt..].TrimStart();
            prefix = indent;
        }

        result.Add(prefix + remaining);
        return result;
    }

    private static string Clip(string text, int offset, int width)
    {
        if (offset >= text.Length)
            return string.Empty;

        var length = Math.Min(width, text.Length - offset);
        return text.Substring(offset, length);
    }
}
