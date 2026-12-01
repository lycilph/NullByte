using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Tests.Infrastructure;

/// <summary>
/// A console for terminal tests: keys are queued by the test and every row that is drawn is recorded.
/// </summary>
internal sealed class FakeTerminalConsole : ITerminalConsole
{
    private readonly Queue<ConsoleKeyInfo> keys = new();
    private readonly Dictionary<int, string> rows = [];
    private readonly HashSet<int> invertedRows = [];
    private readonly Dictionary<int, string> backgrounds = [];
    private readonly Dictionary<int, ConsoleColor> foregroundColors = [];

    public int Width { get; set; } = 40;

    public int Height { get; set; } = 10;

    public bool KeyAvailable => keys.Count > 0;

    public bool Initialized { get; private set; }

    public bool Restored { get; private set; }

    public bool CursorVisible { get; private set; }

    public int CursorColumn { get; private set; }

    public int CursorRow { get; private set; }

    /// <summary>Gets how many rows have been drawn in total.</summary>
    public int RowsWritten { get; private set; }

    /// <summary>Gets the text last drawn on a row, without trailing spaces. Empty when nothing was drawn there.</summary>
    public string Row(int row) => rows.TryGetValue(row, out var text) ? text.TrimEnd() : string.Empty;

    /// <summary>Gets whether the row was last drawn as an inverted bar.</summary>
    public bool IsInverted(int row) => invertedRows.Contains(row);

    public string BackgroundRow(int row) => backgrounds.TryGetValue(row, out var text) ? text : string.Empty;

    public ConsoleColor ForegroundColor(int row) => foregroundColors[row];

    /// <summary>Queues the characters of a text as typed keys.</summary>
    public void Type(string text)
    {
        foreach (var character in text)
            keys.Enqueue(new ConsoleKeyInfo(character, 0, shift: false, alt: false, control: false));
    }

    /// <summary>Queues a key press.</summary>
    public void Press(ConsoleKey key)
        => keys.Enqueue(new ConsoleKeyInfo('\0', key, shift: false, alt: false, control: false));

    /// <summary>Queues a key press with the Control key held.</summary>
    public void Keys(ConsoleKey key, bool control)
        => keys.Enqueue(new ConsoleKeyInfo('\0', key, shift: false, alt: false, control: control));

    public ConsoleKeyInfo ReadKey() => keys.Dequeue();

    public void Initialize() => Initialized = true;

    public void Restore() => Restored = true;

    public void SetCursorVisible(bool visible) => CursorVisible = visible;

    public void SetCursorPosition(int column, int row)
    {
        CursorColumn = column;
        CursorRow = row;
    }

    public void WriteRow(
        int row,
        string text,
        int usableWidth,
        ConsoleColor color,
        bool inverted = false,
        MatrixRainRow? background = null)
    {
        var visibleText = text.Length > usableWidth ? text[..usableWidth] : text.PadRight(usableWidth);
        var visibleBackground = background is null
            ? string.Empty
            : background.Characters.Length > usableWidth
                ? background.Characters[..usableWidth]
                : background.Characters.PadRight(usableWidth);

        rows[row] = background is null || inverted
            ? visibleText
            : string.Concat(Enumerable.Range(0, usableWidth)
                .Select(column => visibleText[column] == ' ' ? visibleBackground[column] : visibleText[column]));
        backgrounds[row] = inverted ? string.Empty : visibleBackground;
        foregroundColors[row] = color;
        RowsWritten++;

        if (inverted)
            invertedRows.Add(row);
        else
            invertedRows.Remove(row);
    }
}
