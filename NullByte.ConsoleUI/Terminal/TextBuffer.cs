namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// The text of a multi-line editor: its lines, the cursor, the scroll position and whether it has
/// been changed since it was last marked clean.
/// </summary>
/// <remarks>
/// Not thread-safe. Owned and used by the terminal UI loop only. Knows nothing about the console.
/// </remarks>
internal sealed class TextBuffer
{
    private const string Indent = "  ";

    private readonly List<string> lines;

    public TextBuffer(string? content)
    {
        // Normalize line endings and split into editable lines.
        lines = [.. (content ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')];
    }

    public IReadOnlyList<string> Lines => lines;

    public string Text => string.Join("\n", lines);

    public int CursorX { get; private set; }

    public int CursorY { get; private set; }

    public int ScrollX { get; private set; }

    public int ScrollY { get; private set; }

    public bool IsDirty { get; private set; }

    public void MarkClean() => IsDirty = false;

    public void Clear()
    {
        lines.Clear();
        lines.Add(string.Empty);
        CursorX = 0;
        CursorY = 0;
        ScrollX = 0;
        ScrollY = 0;
        IsDirty = true;
    }

    /// <summary>Moves the scroll position so the cursor is inside a view of the given size.</summary>
    public void Fit(int viewWidth, int viewHeight)
    {
        viewWidth = Math.Max(1, viewWidth);
        viewHeight = Math.Max(1, viewHeight);

        if (CursorY < ScrollY)
            ScrollY = CursorY;
        if (CursorY >= ScrollY + viewHeight)
            ScrollY = CursorY - viewHeight + 1;

        if (CursorX < ScrollX)
            ScrollX = CursorX;
        if (CursorX >= ScrollX + viewWidth)
            ScrollX = CursorX - viewWidth + 1;
    }

    /// <summary>Applies a typing or cursor key.</summary>
    public void HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.UpArrow:
                if (CursorY > 0)
                {
                    CursorY--;
                    CursorX = Math.Min(CursorX, lines[CursorY].Length);
                }
                break;

            case ConsoleKey.DownArrow:
                if (CursorY < lines.Count - 1)
                {
                    CursorY++;
                    CursorX = Math.Min(CursorX, lines[CursorY].Length);
                }
                break;

            case ConsoleKey.LeftArrow:
                if (CursorX > 0)
                {
                    CursorX--;
                }
                else if (CursorY > 0)
                {
                    CursorY--;
                    CursorX = lines[CursorY].Length;
                }
                break;

            case ConsoleKey.RightArrow:
                if (CursorX < lines[CursorY].Length)
                {
                    CursorX++;
                }
                else if (CursorY < lines.Count - 1)
                {
                    CursorY++;
                    CursorX = 0;
                }
                break;

            case ConsoleKey.Home:
                CursorX = 0;
                break;

            case ConsoleKey.End:
                CursorX = lines[CursorY].Length;
                break;

            case ConsoleKey.Enter:
                var currentLine = lines[CursorY];
                lines[CursorY] = currentLine[..CursorX];
                lines.Insert(CursorY + 1, currentLine[CursorX..]);
                CursorY++;
                CursorX = 0;
                IsDirty = true;
                break;

            case ConsoleKey.Backspace:
                if (CursorX > 0)
                {
                    lines[CursorY] = lines[CursorY].Remove(CursorX - 1, 1);
                    CursorX--;
                    IsDirty = true;
                }
                else if (CursorY > 0)
                {
                    var lineToMerge = lines[CursorY];
                    lines.RemoveAt(CursorY);
                    CursorY--;
                    CursorX = lines[CursorY].Length;
                    lines[CursorY] += lineToMerge;
                    IsDirty = true;
                }
                break;

            case ConsoleKey.Delete:
                if (CursorX < lines[CursorY].Length)
                {
                    lines[CursorY] = lines[CursorY].Remove(CursorX, 1);
                    IsDirty = true;
                }
                else if (CursorY < lines.Count - 1)
                {
                    lines[CursorY] += lines[CursorY + 1];
                    lines.RemoveAt(CursorY + 1);
                    IsDirty = true;
                }
                break;

            case ConsoleKey.Tab:
                // Two spaces for clean script indentation.
                lines[CursorY] = lines[CursorY].Insert(CursorX, Indent);
                CursorX += Indent.Length;
                IsDirty = true;
                break;

            default:
                if (!char.IsControl(key.KeyChar))
                {
                    lines[CursorY] = lines[CursorY].Insert(CursorX, key.KeyChar.ToString());
                    CursorX++;
                    IsDirty = true;
                }
                break;
        }
    }
}
