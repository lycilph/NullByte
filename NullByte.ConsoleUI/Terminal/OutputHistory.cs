namespace NullByte.ConsoleUI.Terminal;

/// <summary>One logical line of output and the color it is drawn in.</summary>
internal sealed record OutputLine(string Text, ConsoleColor Color);

/// <summary>
/// The lines the terminal has printed, newest last, capped at a maximum. Also lays the tail of
/// them out for a screen of a given size.
/// </summary>
/// <remarks>
/// Not thread-safe. Owned and used by the terminal UI loop only.
/// </remarks>
internal sealed class OutputHistory
{
    private readonly List<OutputLine> lines = [];
    private readonly int maximumLines;

    public OutputHistory(int maximumLines)
    {
        if (maximumLines < 1)
            throw new ArgumentOutOfRangeException(nameof(maximumLines), "Maximum history lines must be at least one.");

        this.maximumLines = maximumLines;
    }

    public int Count => lines.Count;

    public IReadOnlyList<OutputLine> Lines => lines;

    /// <summary>
    /// Splits a message into the logical lines it is made of. Windows and old Mac line endings are
    /// normalized first, so every embedded newline becomes its own history entry.
    /// </summary>
    public static string[] SplitLines(string? message)
        => (message ?? string.Empty)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n');

    public void Add(string text, ConsoleColor color)
    {
        lines.Add(new OutputLine(text, color));

        var extraLines = lines.Count - maximumLines;

        if (extraLines > 0)
            lines.RemoveRange(0, extraLines);
    }

    public void Clear() => lines.Clear();

    /// <summary>
    /// Lays the newest lines out for a screen: long lines wrap at <paramref name="width"/>, and at most
    /// <paramref name="height"/> rows are returned. The rows come newest first (the bottom row of the
    /// screen is index 0), and only as many lines are wrapped as are needed to fill the screen.
    /// </summary>
    public List<OutputLine> BuildVisibleRows(int width, int height)
    {
        var rows = new List<OutputLine>();

        for (var index = lines.Count - 1; index >= 0 && rows.Count < height; index--)
        {
            var wrapped = Wrap(lines[index], width);

            for (var part = wrapped.Count - 1; part >= 0 && rows.Count < height; part--)
                rows.Add(wrapped[part]);
        }

        return rows;
    }

    private static List<OutputLine> Wrap(OutputLine line, int width)
    {
        width = Math.Max(1, width);

        if (line.Text.Length <= width)
            return [line];

        var parts = new List<OutputLine>();

        for (var index = 0; index < line.Text.Length; index += width)
        {
            var length = Math.Min(width, line.Text.Length - index);
            parts.Add(new OutputLine(line.Text.Substring(index, length), line.Color));
        }

        return parts;
    }
}
