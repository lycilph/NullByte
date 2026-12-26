using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class BotnetCommandsTests
{
    [Fact]
    public async Task ExecuteAsync_BuyWithoutFunds_ReportsCost()
    {
        using var host = TerminalTestHost.Create();

        var entries = await host.Terminal.ExecuteAsync("botnet buy", TestContext.Current.CancellationToken);

        Assert.Equal("A new node costs $1,000.00.", Assert.Single(entries).Text);
    }
}
