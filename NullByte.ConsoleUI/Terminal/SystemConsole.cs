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
            try { return Math.Max(2, Console.WindowWidth); }
            catch { return 80; }
        }
    }

    public int Height
    {
        get
        {
            try { return Math.Max(2, Console.WindowHeight); }
            catch { return 25; }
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
            // Some hosts do not support cursor manipulation during initialization.
        }
    }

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

    public void WriteRow(
        int row,
        string text,
        int usableWidth,
        ConsoleColor color,
        bool inverted = false,
        string? background = null,
        ConsoleColor backgroundColor = ConsoleColor.DarkGreen)
    {
        if (text.Length > usableWidth)
            text = text[..usableWidth];
        if (background is { Length: > 0 } && background.Length > usableWidth)
            background = background[..usableWidth];

        Console.SetCursorPosition(0, row);
        var previousForeground = Console.ForegroundColor;
        var previousBackground = Console.BackgroundColor;

        if (inverted)
        {
            Console.BackgroundColor = color;
            Console.ForegroundColor = ConsoleColor.Black;
            Console.Write(text);
            if (text.Length < usableWidth)
                Console.Write(new string(' ', usableWidth - text.Length));
        }
        else if (background is null)
        {
            Console.ForegroundColor = color;
            Console.Write(text);
            if (text.Length < usableWidth)
                Console.Write(new string(' ', usableWidth - text.Length));
        }
        else
        {
            var column = 0;
            while (column < usableWidth)
            {
                var foreground = column < text.Length && text[column] != ' ';
                var start = column;
                while (column < usableWidth && (column < text.Length && text[column] != ' ') == foreground)
                    column++;

                var run = new char[column - start];
                for (var index = start; index < column; index++)
                    run[index - start] = foreground
                        ? text[index]
                        : index < background.Length ? background[index] : ' ';

                Console.ForegroundColor = foreground ? color : backgroundColor;
                Console.Write(run);
            }
        }

        Console.ForegroundColor = previousForeground;
        Console.BackgroundColor = previousBackground;
    }
}
