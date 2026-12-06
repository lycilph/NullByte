using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalCommandDispatcherTests
{
    [Fact]
    public async Task Dispatch_HelpCommand_ListsSupportedGameCommands()
    {
        await using var game = CreateGame();
        var dispatcher = new TerminalCommandDispatcher(game);

        var result = dispatcher.Dispatch("help");

        Assert.False(result.ClearOutput);
        Assert.Contains(result.Output, entry => entry.Text == "Available commands:");
        Assert.Contains(result.Output, entry => entry.Text.Contains("hack <hostname>"));
        Assert.Contains(result.Output, entry => entry.Text.Contains("network"));
        Assert.Contains(result.Output, entry => entry.Text.Contains("cancel"));
    }

    [Fact]
    public async Task Dispatch_StatusCommand_ReportsCurrentGameSnapshotAndClock()
    {
        await using var game = CreateGame(playerMoney: 125);

        var result = new TerminalCommandDispatcher(game).Dispatch("status");

        Assert.Contains(result.Output, entry => entry.Text == "Player funds: $125");
        Assert.Contains(result.Output, entry => entry.Text == "Discovered servers: 1");
        Assert.Contains(result.Output, entry => entry.Text == "Game speed: 1x");
        Assert.Contains(result.Output, entry => entry.Text == "Active operations: 0");
    }

    [Fact]
    public async Task Dispatch_NetworkCommand_ListsDiscoveredServers()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("network");

        Assert.Equal("Discovered network:", result.Output[0].Text);
        Assert.Contains(result.Output, entry => entry.Text.Contains("home"));
    }

    [Fact]
    public async Task Dispatch_HackCommandWithoutHostname_ReturnsUsage()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("hack");

        Assert.Contains(result.Output, entry => entry.Text == "Usage: hack <hostname>");
    }

    [Fact]
    public async Task Dispatch_ClearCommand_ReturnsClearResult()
    {
        await using var game = CreateGame();

        var result = new TerminalCommandDispatcher(game).Dispatch("clear");

        Assert.True(result.ClearOutput);
        Assert.Empty(result.Output);
    }

    private static Game CreateGame(decimal playerMoney = 0)
    {
        var network = new Network();
        network.AddServer(new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true));

        return new Game(
            new GameState(new Player(playerMoney), network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance);
    }
}
