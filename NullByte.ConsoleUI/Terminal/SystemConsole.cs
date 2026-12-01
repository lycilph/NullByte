namespace NullByte.ConsoleUI.Terminal;

internal sealed class SystemConsole : ITerminalConsole
{
    public int Width { get { try { return Math.Max(2, Console.WindowWidth); } catch { return 80; } } }
    public int Height { get { try { return Math.Max(2, Console.WindowHeight); } catch { return 25; } } }
    public bool KeyAvailable => Console.KeyAvailable;
    public ConsoleKeyInfo ReadKey() => Console.ReadKey(intercept: true);

    public void Initialize()
    {
        try
        {
            Console.CursorVisible = false;
            Console.ForegroundColor = TerminalColors.Output;
            Console.Clear();
        }
        catch
        {
            // Some hosts do not support cursor manipulation; rendering will retry.
        }
    }

    public void ClearScreen() => Console.Clear();

    public void Restore()
    {
        try
        {
            Console.SetCursorPosition(0, Math.Max(0, Height - 1));
            Console.ForegroundColor = TerminalColors.Output;
            Console.WriteLine();
            Console.CursorVisible = true;
        }
        catch
        {
            // The console may already be closing.
        }
    }

    public void SetCursorVisible(bool visible) => Console.CursorVisible = visible;
    public void SetCursorPosition(int column, int row) => Console.SetCursorPosition(column, row);

    public void WriteRow(int row, string text, int usableWidth, ConsoleColor color, bool inverted = false)
    {
        if (text.Length > usableWidth)
            text = text[..usableWidth];

        Console.SetCursorPosition(0, row);
        var previousForeground = Console.ForegroundColor;
        var previousBackground = Console.BackgroundColor;

        try
        {
            // Set both colors for every row so a row that was inverted in the previous
            // frame is explicitly returned to the normal background on the next draw.
            Console.ForegroundColor = inverted ? ConsoleColor.Black : color;
            Console.BackgroundColor = inverted ? color : previousBackground;

            // Write a complete padded row in one operation, clearing any longer text
            // (or inverted fill) left behind by the previous frame.
            Console.Write(text.PadRight(usableWidth));
        }
        finally
        {
            Console.ForegroundColor = previousForeground;
            Console.BackgroundColor = previousBackground;
        }
    }
}
