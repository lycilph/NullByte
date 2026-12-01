using System.Text;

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

    public void WriteFrame(
        IReadOnlyList<string> textRows,
        int usableWidth,
        ConsoleColor color,
        IReadOnlyList<MatrixRainRow> backgrounds,
        IReadOnlySet<int>? invertedRows = null)
    {
        var frame = new StringBuilder(textRows.Count * (usableWidth + 32));
        var foregroundColor = GetAnsiForeground(color);
        var invertedBackground = GetAnsiBackground(color);

        for (var row = 0; row < textRows.Count; row++)
        {
            frame.Append("\u001b[").Append(row + 1).Append(";1H");

            var text = textRows[row];
            if (invertedRows?.Contains(row) == true)
            {
                frame.Append("\u001b[30;").Append(invertedBackground).Append('m');
                for (var column = 0; column < usableWidth; column++)
                    frame.Append(column < text.Length ? text[column] : ' ');

                frame.Append("\u001b[0m").Append(foregroundColor);
                continue;
            }

            var background = backgrounds[row];
            var currentForeground = false;
            var currentIntensity = -1;
            frame.Append(foregroundColor);

            for (var column = 0; column < usableWidth; column++)
            {
                var isForeground = column < text.Length && text[column] != ' ';
                var intensity = !isForeground && column < background.Intensities.Length
                    ? background.Intensities[column]
                    : (char)0;

                if (isForeground != currentForeground || (!isForeground && intensity != currentIntensity))
                {
                    frame.Append(isForeground || intensity == 0
                        ? foregroundColor
                        : $"\u001b[38;2;0;{(int)intensity};0m");
                    currentForeground = isForeground;
                    currentIntensity = intensity;
                }

                frame.Append(isForeground
                    ? text[column]
                    : column < background.Characters.Length ? background.Characters[column] : ' ');
            }
        }

        frame.Append("\u001b[0m");
        Console.Write(frame.ToString());
    }

    private static string GetAnsiForeground(ConsoleColor color)
        => color switch
        {
            ConsoleColor.Green => "\u001b[38;2;0;255;0m",
            ConsoleColor.Cyan => "\u001b[96m",
            _ => "\u001b[39m"
        };

    private static string GetAnsiBackground(ConsoleColor color)
        => color switch
        {
            ConsoleColor.Cyan => "106",
            _ => "40"
        };

    public void WriteRow(
        int row,
        string text,
        int usableWidth,
        ConsoleColor color,
        bool inverted = false,
        MatrixRainRow? background = null)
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
                var intensity = column < background.Intensities.Length
                    ? background.Intensities[column]
                    : (char)0;
                var start = column++;

                while (column < usableWidth)
                {
                    var nextForeground = column < text.Length && text[column] != ' ';
                    var nextIntensity = column < background.Intensities.Length
                        ? background.Intensities[column]
                        : (char)0;

                    if (nextForeground != foreground || (!foreground && nextIntensity != intensity))
                        break;

                    column++;
                }

                var run = new char[column - start];
                for (var index = start; index < column; index++)
                {
                    run[index - start] = foreground
                        ? text[index]
                        : index < background.Characters.Length ? background.Characters[index] : ' ';
                }

                if (foreground || intensity == 0)
                {
                    Console.ForegroundColor = color;
                }
                else
                {
                    // True-colour ANSI lets each character in the rain use its own fade level.
                    Console.Write($"\u001b[38;2;0;{(int)intensity};0m");
                }

                Console.Write(run);

                if (!foreground)
                    Console.ForegroundColor = color;
            }
        }

        Console.ForegroundColor = previousForeground;
        Console.BackgroundColor = previousBackground;
    }
}
