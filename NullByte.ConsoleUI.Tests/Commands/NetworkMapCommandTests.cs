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
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[>H] home"));
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[ S] alpha"));
        Assert.DoesNotContain(harness.Terminal.Screen.Lines, line => line.Contains("hidden"));
    }

    [Fact]
    public async Task NetworkCommand_CentresInitialViewportOnCurrentServer()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();
        Assert.True(harness.Session.Services.Network.Connect("alpha").Succeeded);

        var snapshot = harness.Session.Services.Network.GetDiscoveredNetwork();
        var layout = NullByte.ConsoleUI.NetworkMap.NetworkMapLayout.Create(snapshot);
        var current = layout.Nodes.Single(node => node.IsCurrent);
        var minX = Math.Min(0, layout.Nodes.Min(node => node.X) - 2);
        var minY = Math.Min(0, layout.Nodes.Min(node => node.Y) - 2);
        var expectedFocusX = current.X - minX + current.Width / 2;
        var expectedFocusY = current.Y - minY + 1;

        await harness.RunAsync("network");

        Assert.NotNull(harness.Terminal.Screen);
        Assert.Equal(expectedFocusX, harness.Terminal.Screen.FocusX);
        Assert.Equal(expectedFocusY, harness.Terminal.Screen.FocusY);
    }

    [Fact]
    public async Task GlobalCtrlMHotkey_DispatchesNetworkCommandAndRefreshesTheMap()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();

        Assert.True(harness.Terminal.Press(ConsoleKey.M, ConsoleModifiers.Control));
        await harness.DispatchQueuedCommandsAsync();

        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains("NETWORK MAP", harness.Terminal.Screen.Title);
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[ S] alpha"));
        Assert.DoesNotContain(harness.Terminal.Screen.Lines, line => line.Contains("hidden"));

        harness.Session.Services.Network.Scan("alpha");

        Assert.True(harness.Terminal.Press(ConsoleKey.M, ConsoleModifiers.Control));
        await harness.DispatchQueuedCommandsAsync();

        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[ S] hidden"));
    }

    [Fact]
    public async Task GlobalCtrlM_RefreshesAnAlreadyOpenMapInsteadOfTogglingItClosed()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();

        await harness.RunAsync("network");
        Assert.NotNull(harness.Terminal.Screen);

        Assert.True(harness.Terminal.Press(ConsoleKey.M, ConsoleModifiers.Control));
        await harness.DispatchQueuedCommandsAsync();

        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains("NETWORK MAP", harness.Terminal.Screen.Title);
    }

    [Fact]
    public void PlainM_DoesNotTriggerTheGlobalHotkey()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();

        var handled = harness.Terminal.Press(ConsoleKey.M);

        Assert.False(handled);
        Assert.Null(harness.Terminal.Screen);
        Assert.Empty(harness.Terminal.TakeQueuedCommands());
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
