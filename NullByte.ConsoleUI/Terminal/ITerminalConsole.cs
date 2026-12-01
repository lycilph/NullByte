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

    /// <summary>Reads a key without echoing it.</summary>
    ConsoleKeyInfo ReadKey();

    /// <summary>Prepares the console for the terminal: hides the cursor and clears the screen.</summary>
    void Initialize();

    /// <summary>Clears the visible console viewport.</summary>
    void ClearScreen();

    /// <summary>Puts the console back the way a normal command line expects it.</summary>
    void Restore();

    void SetCursorVisible(bool visible);

    void SetCursorPosition(int column, int row);

    /// <summary>
    /// Writes one full row: the text clipped to <paramref name="usableWidth"/> and padded with spaces,
    /// so that whatever was on the row before is overwritten. An inverted row is drawn as a bar:
    /// the color is the background and the text is dark.
    /// </summary>
    void WriteRow(int row, string text, int usableWidth, ConsoleColor color, bool inverted = false);
}
