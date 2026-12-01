using System.Diagnostics;
using System.Text;
using NullByte.ConsoleUI.Terminal;

namespace NullByte.ConsoleUI.Startup;

/// <summary>
/// TextWriter for the boot sequence that composites its text over a Matrix rain background.
/// </summary>
internal sealed class MatrixRainBootScreen : TextWriter
{
    private readonly ITerminalConsole console;
    private readonly MatrixRain rain;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(80);
    private readonly Stopwatch renderTimer = Stopwatch.StartNew();
    private readonly List<char[]> lines = [];
    private readonly Stopwatch totalRenderTimer = new();
    private TimeSpan rainRenderTime;
    private TimeSpan consoleRenderTime;
    private int renderCount;
    private bool hasRendered;
    private int width;
    private int height;
    private int cursorX;
    private int cursorY;
    private bool disposed;

    public MatrixRainBootScreen(ITerminalConsole console, MatrixRain? rain = null)
    {
        ArgumentNullException.ThrowIfNull(console);
        this.console = console;
        this.rain = rain ?? new MatrixRain();
        console.Initialize();
        EnsureSize();
    }

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
    {
        EnsureSize();

        switch (value)
        {
            case '\r':
                cursorX = 0;
                return;
            case '\n':
                cursorX = 0;
                cursorY++;
                EnsureCursorLine();
                return;
            default:
                if (cursorX >= width)
                {
                    cursorX = 0;
                    cursorY++;
                }

                EnsureCursorLine();
                lines[cursorY][cursorX++] = value;
                return;
        }
    }

    public override void Write(string? value)
    {
        if (value is null)
            return;

        foreach (var character in value)
            Write(character);
    }

    public override Task WriteAsync(string? value)
    {
        Write(value);
        return Task.CompletedTask;
    }

    public override Task WriteLineAsync(string? value)
    {
        Write(value);
        Write('\n');
        RenderIfDue();
        return Task.CompletedTask;
    }

    public override Task WriteLineAsync()
    {
        Write('\n');
        RenderIfDue();
        return Task.CompletedTask;
    }

    public override void Flush() => RenderIfDue();

    public override Task FlushAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RenderIfDue();
        return Task.CompletedTask;
    }

    public async Task DelayAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        while (stopwatch.Elapsed < duration)
        {
            var remaining = duration - stopwatch.Elapsed;
            var untilRefresh = RefreshInterval - renderTimer.Elapsed;
            var delay = untilRefresh > TimeSpan.Zero && untilRefresh < remaining
                ? untilRefresh
                : remaining;

            await Task.Delay(delay, cancellationToken);
            RenderIfDue();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !disposed)
        {
            disposed = true;
            console.Restore();
            WriteDiagnostics();
        }

        base.Dispose(disposing);
    }

    private void WriteDiagnostics()
    {
        var report =
            $"[boot-profile] renders={renderCount}, total-render={totalRenderTimer.Elapsed.TotalMilliseconds:F0}ms, " +
            $"rain={rainRenderTime.TotalMilliseconds:F0}ms, console={consoleRenderTime.TotalMilliseconds:F0}ms";

        var path = Path.Combine(Path.GetTempPath(), "nullbyte-boot-profile.txt");

        try
        {
            File.WriteAllText(path, report);
        }
        catch (IOException)
        {
            Console.Error.WriteLine($"Could not write boot profile to {path}: {report}");
        }
        catch (UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not write boot profile to {path}: {report}");
        }
    }

    private void EnsureSize()
    {
        var newWidth = Math.Max(1, console.Width - 1);
        var newHeight = Math.Max(1, console.Height);
        if (newWidth == width && newHeight == height)
            return;

        width = newWidth;
        height = newHeight;

        for (var index = 0; index < lines.Count; index++)
        {
            var resized = CreateLine();
            Array.Copy(lines[index], resized, Math.Min(lines[index].Length, resized.Length));
            lines[index] = resized;
        }

        cursorX = Math.Min(cursorX, width);
        EnsureCursorLine();
    }

    private void EnsureCursorLine()
    {
        while (lines.Count <= cursorY)
            lines.Add(CreateLine());

        while (cursorY >= height)
        {
            lines.RemoveAt(0);
            lines.Add(CreateLine());
            cursorY--;
        }
    }

    private char[] CreateLine()
    {
        var line = new char[width];
        Array.Fill(line, ' ');
        return line;
    }

    private void RenderIfDue()
    {
        if (hasRendered && renderTimer.Elapsed < RefreshInterval)
            return;

        Render();
    }

    private void Render()
    {
        EnsureSize();
        renderCount++;
        totalRenderTimer.Start();

        var rainTimer = Stopwatch.StartNew();
        var background = rain.RenderFrame(width, height);
        rainTimer.Stop();
        rainRenderTime += rainTimer.Elapsed;

        console.SetCursorVisible(false);

        var consoleTimer = Stopwatch.StartNew();
        for (var row = 0; row < height; row++)
        {
            var text = row < lines.Count ? new string(lines[row]).TrimEnd() : string.Empty;
            console.WriteRow(
                row,
                text,
                width,
                TerminalColors.Output,
                background: background[row]);
        }

        consoleTimer.Stop();
        consoleRenderTime += consoleTimer.Elapsed;
        totalRenderTimer.Stop();

        hasRendered = true;
        renderTimer.Restart();
    }
}
