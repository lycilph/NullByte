using NullByte.ConsoleUI.Terminal;
using NullByte.ConsoleUI.Tests.Infrastructure;

namespace NullByte.ConsoleUI.Tests.Terminal;

public sealed class FullScreenSessionTests
{
    [Fact]
    public async Task Escape_ClosesTheFullScreenSessionAndRestoresTerminal()
    {
        var terminal = new FakeTerminal();
        var session = terminal.ShowFullScreen(new FullScreenView("Map", ["home"]));

        Assert.NotNull(terminal.Screen);
        Assert.False(session.Closed.IsCompleted);

        Assert.True(terminal.Press(ConsoleKey.Escape));
        await session.Closed;

        Assert.Null(terminal.Screen);
    }
}
