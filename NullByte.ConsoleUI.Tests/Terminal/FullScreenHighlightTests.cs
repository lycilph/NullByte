using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Tests.Infrastructure;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class FullScreenHighlightTests
{
    [Fact]
    public async Task UpdatingTheView_ClearsThePreviousInvertedRowAndItsOldText()
    {
        var console = new FakeTerminalConsole { Width = 40, Height = 6 };
        var terminal = new ThreadSafeConsoleTerminal(console);
        var session = terminal.ShowFullScreen(new FullScreenView(
            "Menu",
            ["A long selected line whose old trailing text should be cleared", "Another option"],
            SelectableLines: [0, 1]));

        terminal.ProcessFrame();
        Assert.Equal(1, console.ClearScreenCalls);
        Assert.True(console.IsInverted(1));

        console.Press(ConsoleKey.Enter);
        terminal.ProcessFrame();

        var update = terminal.UpdateFullScreenAsync(
            session,
            new FullScreenView("Menu", ["Short replacement", "New selected option"], SelectableLines: [1]));
        terminal.ProcessFrame();
        await update;

        Assert.Equal(2, console.ClearScreenCalls);
        Assert.Equal("Short replacement", console.Row(1));
        Assert.False(console.IsInverted(1));
        Assert.True(console.IsInverted(2));

        session.Dispose();
        terminal.ProcessFrame();
        await terminal.DisposeAsync();
    }
}
