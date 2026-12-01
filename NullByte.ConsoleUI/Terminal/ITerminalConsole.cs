namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// The few things the terminal needs from the real console. Everything that touches
/// <see cref="Console"/> sits behind this seam, so the rest of the terminal can be tested without one.
/// </summary>
/// <remarks>
/// Not thread-safe. Used by the terminal UI loop only.
/// </remarks>
internal interface ITerminalConsole
{
    /// <summary>Gets the window width in columns (at least two, a sensible default when it cannot be read).</summary>
    int Width { get; }

    /// <summary>Gets the window height in rows (at least two, a sensible default when it cannot be read).</summary>
    int Height { get; }

    bool KeyAvailable { get; }
    ConsoleKeyInfo ReadKey();
    void Initialize();
    void Restore();
    void SetCursorVisible(bool visible);
    void SetCursorPosition(int column, int row);

    /// <summary>
    /// Writes one full row. When a background is supplied, spaces in the foreground text are transparent
    /// and reveal the background. Inverted rows remain solid selection bars.
    /// </summary>
    void WriteRow(
        int row,
        string text,
        int usableWidth,
        ConsoleColor color,
        bool inverted = false,
        MatrixRainRow? background = null);

    /// <summary>
    /// Writes a complete frame. Implementations can override this to batch terminal output.
    /// </summary>
    void WriteFrame(
        IReadOnlyList<string> textRows,
        int usableWidth,
        ConsoleColor color,
        IReadOnlyList<MatrixRainRow> backgrounds,
        IReadOnlySet<int>? invertedRows = null)
    {
        for (var row = 0; row < textRows.Count; row++)
            WriteRow(row, textRows[row], usableWidth, color, invertedRows?.Contains(row) == true, backgrounds[row]);
    }
}
