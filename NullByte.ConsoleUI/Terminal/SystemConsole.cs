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
            // Compose the complete row before writing. Changing Console.ForegroundColor and writing
            // each intensity run separately is particularly expensive in Windows Terminal.
            var output = new StringBuilder(usableWidth * 12);
            var activeStyle = -1;

            for (var column = 0; column < usableWidth; column++)
            {
                var foreground = column < text.Length && text[column] != ' ';
                var intensity = column < background.Intensities.Length
                    ? background.Intensities[column]
                    : (char)0;
                var style = foreground || intensity == 0
                    ? GetAnsiForegroundCode(color)
                    : -1 - (int)intensity;

                if (style != activeStyle)
                {
                    output.Append(style >= 0
                        ? $"\u001b[{style}m"
                        : $"\u001b[38;2;0;{intensity};0m");
                    activeStyle = style;
                }

                output.Append(foreground
                    ? text[column]
                    : column < background.Characters.Length ? background.Characters[column] : ' ');
            }

            output.Append("\u001b[0m");
            Console.Write(output);
        }

        Console.ForegroundColor = previousForeground;
        Console.BackgroundColor = previousBackground;
    }

    private static int GetAnsiForegroundCode(ConsoleColor color)
    {
        var value = (int)color;
        return value < 8 ? 30 + value : 90 + value - 8;
    }
}
