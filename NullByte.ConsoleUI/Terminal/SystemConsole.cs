namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// <see cref="ITerminalConsole"/> on top of <see cref="Console"/>.
/// </summary>
internal sealed class SystemConsole : ITerminalConsole
{
    public int Width
    {
        get
        {
            try
            {
                return Math.Max(2, Console.WindowWidth);
            }
            catch
            {
                return 80;
            }
        }
    }

    public int Height
    {
        get
        {
            try
            {
                return Math.Max(2, Console.WindowHeight);
            }
            catch
            {
                return 25;
            }
        }
    }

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
            /*
             * Some hosts do not support cursor manipulation.
             * Rendering will make another attempt and provide a clearer
             * exception if the host is fundamentally incompatible.
             */
        }
    }

    public void Restore()
    {
        try
        {
            var finalRow = Math.Max(0, Height - 1);

            Console.SetCursorPosition(0, finalRow);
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

        if (inverted)
        {
            Console.BackgroundColor = color;
            Console.ForegroundColor = ConsoleColor.Black;
        }
        else
        {
            Console.ForegroundColor = color;
        }

        Console.Write(text);

        var remaining = usableWidth - text.Length;

        if (remaining > 0)
            Console.Write(new string(' ', remaining));

        Console.ForegroundColor = previousForeground;
        Console.BackgroundColor = previousBackground;
    }
}
