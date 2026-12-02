using NullByte.ConsoleUI.Tests.Infrastructure;
using NullByte.Core.Domain;
using NullByte.Core.Narrative;
using NullByte.Core.Programs;

namespace NullByte.ConsoleUI.Tests.Commands;

public sealed class NetworkMapCommandTests
{
    [Fact]
    public async Task NetworkCommand_IsUnavailableUntilProgramIsPurchased()
    {
        var harness = CreateHarnessWithDiscoveredNetwork(purchaseProgram: false);
        Assert.False(harness.Registry.TryGet("network", out _));
        await harness.RunAsync("darkweb buy network-map");
        Assert.True(harness.Registry.TryGet("network", out _));
        await harness.RunAsync("network");
        Assert.NotNull(harness.Terminal.Screen);
    }

    [Fact]
    public async Task NetworkCommand_OpensMapOfDiscoveredServers()
    {
        var harness = CreateHarnessWithDiscoveredNetwork();
        await harness.RunAsync("network");
        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains("NETWORK MAP", harness.Terminal.Screen.Title);
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("@[H] home"));
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[S] alpha"));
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
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[S] alpha"));
        Assert.DoesNotContain(harness.Terminal.Screen.Lines, line => line.Contains("hidden"));
        harness.Session.Services.Network.Scan("alpha");
        Assert.True(harness.Terminal.Press(ConsoleKey.M, ConsoleModifiers.Control));
        await harness.DispatchQueuedCommandsAsync();
        Assert.NotNull(harness.Terminal.Screen);
        Assert.Contains(harness.Terminal.Screen.Lines, line => line.Contains("[S] hidden"));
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
    public async Task GlobalCtrlM_UsesTheNewCommandRegistryAfterSessionReplacement()
    {
        var terminal = new FakeTerminal();
        var tutorial = ConsoleTestSetup.CreateHarness(new ConsoleTestOptions
        {
            Terminal = terminal,
            ProgressionMode = NarrativeProgressionMode.Tutorial
        });
        Assert.False(tutorial.Registry.TryGet("network", out _));

        var freeplay = ConsoleTestSetup.CreateHarness(new ConsoleTestOptions
        {
            Terminal = terminal,
            ProgressionMode = NarrativeProgressionMode.Freeplay,
            Money = 1_000
        });
        Assert.True(freeplay.Session.Services.Programs.Purchase(ProgramCatalog.NetworkMapId).Succeeded);
        Assert.True(freeplay.Registry.TryGet("network", out _));

        Assert.True(terminal.Press(ConsoleKey.M, ConsoleModifiers.Control));
        await freeplay.DispatchQueuedCommandsAsync();

        Assert.NotNull(terminal.Screen);
        Assert.Contains("NETWORK MAP", terminal.Screen.Title);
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

    private static ConsoleTestHarness CreateHarnessWithDiscoveredNetwork(bool purchaseProgram = true)
    {
        var home = TestGameFactory.CreateServer("home");
        var alpha = TestGameFactory.CreateServer("alpha");
        var hidden = TestGameFactory.CreateServer("hidden");
        var network = TestGameFactory.CreateNetwork(home, alpha, hidden);
        network.Connect("home", "alpha");
        network.Connect("alpha", "hidden");
        var state = new GameState(new Player(home.Id, startingMoney: 1_000), network);
        var harness = ConsoleTestSetup.CreateHarness(new ConsoleTestOptions { State = state });
        harness.Session.Services.Network.Scan("home");
        if (purchaseProgram)
            Assert.True(harness.Session.Services.Programs.Purchase(ProgramCatalog.NetworkMapId).Succeeded);
        return harness;
    }
}
