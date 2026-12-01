using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Tests.Infrastructure;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class MatrixRainRenderingTests
{
    [Fact]
    public void FullScreenView_renders_rain_behind_text_and_keeps_selection_inverted()
    {
        var console = new FakeTerminalConsole { Width = 40, Height = 10 };
        var terminal = new ThreadSafeConsoleTerminal(console);
        var session = terminal.ShowFullScreen(new FullScreenView(
            string.Empty,
            ["", "SYSTEM CHANNEL", "Narrative text", "", "Selected choice"],
            Color: ConsoleColor.Cyan,
            InvertedRows: new HashSet<int> { 4 },
            HasMatrixRainBackground: true));

        terminal.ProcessFrame();

        Assert.NotEmpty(console.BackgroundRow(0));
        Assert.Equal(ConsoleColor.Cyan, console.ForegroundColor(2));
        Assert.Contains(console.Row(2), character => character == 'N');
        Assert.True(console.IsInverted(5));
        Assert.DoesNotContain(console.BackgroundRow(5), character => character != ' ');
        session.Dispose();
        terminal.ProcessFrame();
    }

    [Fact]
    public void FullScreenView_with_rain_redraws_without_keyboard_input()
    {
        var console = new FakeTerminalConsole { Width = 40, Height = 10 };
        var terminal = new ThreadSafeConsoleTerminal(console);
        _ = terminal.ShowFullScreen(new FullScreenView(string.Empty, [], HasMatrixRainBackground: true));

        terminal.ProcessFrame();
        var rowsAfterFirstFrame = console.RowsWritten;
        for (var frame = 0; frame < 5; frame++)
            terminal.ProcessFrame();

        Assert.True(console.RowsWritten > rowsAfterFirstFrame);
    }
}
