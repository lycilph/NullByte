using NullByte.ConsoleUI.Tests.Infrastructure;
using NullByte.Core.Domain;

namespace NullByte.ConsoleUI.Tests.Commands;

public sealed class NetworkMapCommandTests
{
    [Fact]
    public async Task NetworkCommand_OpensMapOfDiscoveredServers()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();

        await harness.RunAsync("network");

        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains("NETWORK MAP", harness.Terminal.Screen.Title);
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[ H] home"));
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[ S] alpha"));
        Assert.DoesNotContain(harness.Terminal.Screen.Lines, line => line.Contains("hidden"));
    }

    [Fact]
    public void GlobalMHotkey_OpensTheSameNetworkMap()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();
        harness.Terminal.SetInputEnabled(false);

        var handled = harness.Terminal.Press(ConsoleKey.M);

        Assert.True(handled);
        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains("NETWORK MAP", harness.Terminal.Screen.Title);
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[ S] alpha"));
    }

    [Fact]
    public void GlobalMHotkey_DoesNotStealCommandInput()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();

        var handled = harness.Terminal.Press(ConsoleKey.M);

        Assert.False(handled);
        Assert.Null(harness.Terminal.Screen);
    }

    private static ConsoleTestHarness CreateHarnessWithDiscoveredNetwork()
    {
        var home = TestGameFactory.CreateServer("home");
        var alpha = TestGameFactory.CreateServer("alpha");
        var hidden = TestGameFactory.CreateServer("hidden");
        var network = TestGameFactory.CreateNetwork(home, alpha, hidden);
        network.Connect("home", "alpha");
        network.Connect("alpha", "hidden");

        var state = new GameState(new Player(home.Id), network);
        var harness = ConsoleTestSetup.CreateHarness(new ConsoleTestOptions { State = state });

        harness.Session.Services.Network.Scan("home");
        return harness;
    }
}
