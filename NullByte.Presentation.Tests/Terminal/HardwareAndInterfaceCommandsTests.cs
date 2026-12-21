using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class HardwareAndInterfaceCommandsTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExecuteAsync_Hardware_ListBuyAndRejectionsUseSharedTerminalFlow()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        var listed = await host.Terminal.ExecuteAsync("hardware", TestCancellation);
        Assert.Contains(listed, entry => entry.Text.Contains("Kestrel-IX (kestrel-ix)", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("$250,000", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("Permanent", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("unaffordable", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("presentation.enhanced-interface", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("Requires: none", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("premium operator cyberdeck", StringComparison.Ordinal));

        var unaffordable = await host.Terminal.ExecuteAsync("hardware buy kestrel-ix", TestCancellation);
        var unaffordableEntry = Assert.Single(unaffordable);
        Assert.Equal(TerminalEntryKind.Error, unaffordableEntry.Kind);
        Assert.Contains("250,000", unaffordableEntry.Text, StringComparison.Ordinal);
        Assert.Equal(0m, host.Game.Current.Player.Money);
        Assert.Empty(host.Game.Current.Hardware!.OwnedHardwareIds);

        await host.Game.SendAsync(new EarnMoneyCommand(250_000m), Actor.Terminal, TestCancellation);

        Assert.Equal(["buy"], await CandidatesAsync(host, "hardware"));
        Assert.Equal(
            [GameContent.KestrelIxHardwareId],
            await CandidatesAsync(host, "hardware", 1, "", "buy"));

        var bought = await host.Terminal.ExecuteAsync("hardware buy Kestrel-IX", TestCancellation);
        Assert.Equal("Bought Kestrel-IX for $250,000.", Assert.Single(bought).Text);
        Assert.Equal(0m, host.Game.Current.Player.Money);
        Assert.Equal(
            [GameContent.KestrelIxHardwareId],
            host.Game.Current.Hardware!.OwnedHardwareIds);
        Assert.Equal(
            [PresentationUnlockIds.EnhancedInterface],
            host.Game.Current.Hardware.PresentationUnlockIds);

        var listedAfter = await host.Terminal.ExecuteAsync("hardware", TestCancellation);
        Assert.Contains(listedAfter, entry => entry.Text.Contains("owned", StringComparison.Ordinal));

        var alreadyOwned = await host.Terminal.ExecuteAsync("hardware buy kestrel-ix", TestCancellation);
        var ownedError = Assert.Single(alreadyOwned);
        Assert.Equal(TerminalEntryKind.Error, ownedError.Kind);
        Assert.Equal("You already own Kestrel-IX.", ownedError.Text);

        var unknown = await host.Terminal.ExecuteAsync("hardware buy missing", TestCancellation);
        Assert.Equal("Unknown hardware: 'missing'.", Assert.Single(unknown).Text);
        var buyUsage = await host.Terminal.ExecuteAsync("hardware buy", TestCancellation);
        Assert.Equal("Usage: hardware buy <hardware>", Assert.Single(buyUsage).Text);
        var usage = await host.Terminal.ExecuteAsync("hardware inspect", TestCancellation);
        Assert.Equal("Usage: hardware [buy <hardware>]", Assert.Single(usage).Text);
    }

    [Fact]
    public async Task ExecuteAsync_Interface_ListsLocksAndSwitchesWithPersistedPreference()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        var settings = new SettingsService(settingsPath);
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            useSession: true,
            settings: settings);
        Assert.NotNull(host.InterfaceSelection);

        var listed = await host.Terminal.ExecuteAsync("interface", TestCancellation);
        Assert.Contains(listed, entry => entry.Text.Contains("blue — Blue (current)", StringComparison.Ordinal));
        Assert.Contains(
            listed,
            entry => entry.Text.Contains("enhanced — Enhanced (locked (requires Kestrel-IX))", StringComparison.Ordinal));

        var locked = await host.Terminal.ExecuteAsync("interface enhanced", TestCancellation);
        var lockedEntry = Assert.Single(locked);
        Assert.Equal(TerminalEntryKind.Error, lockedEntry.Kind);
        Assert.Contains("Kestrel-IX", lockedEntry.Text, StringComparison.Ordinal);
        Assert.Equal(InterfaceKind.Blue, host.InterfaceSelection!.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Blue, settings.Load().Interface);

        Assert.Equal(["blue", "enhanced"], await CandidatesAsync(host, "interface"));

        await host.Game.SendAsync(new EarnMoneyCommand(250_000m), Actor.Terminal, TestCancellation);
        await host.Terminal.ExecuteAsync("hardware buy kestrel-ix", TestCancellation);

        Assert.True(host.InterfaceSelection.IsEnhancedUnlocked);
        Assert.Equal(InterfaceKind.Blue, host.InterfaceSelection.EffectiveInterface);
        var unlockedList = await host.Terminal.ExecuteAsync("interface", TestCancellation);
        Assert.Contains(
            unlockedList,
            entry => entry.Text.Contains("enhanced — Enhanced (available)", StringComparison.Ordinal));

        var switched = await host.Terminal.ExecuteAsync("interface ENHANCED", TestCancellation);
        var switchedEntry = Assert.Single(switched);
        Assert.Equal(TerminalEntryKind.System, switchedEntry.Kind);
        Assert.Equal("Interface set to Enhanced.", switchedEntry.Text);
        Assert.Equal(InterfaceKind.Enhanced, host.InterfaceSelection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);

        var back = await host.Terminal.ExecuteAsync("interface blue", TestCancellation);
        Assert.Equal("Interface set to Blue.", Assert.Single(back).Text);
        Assert.Equal(InterfaceKind.Blue, host.InterfaceSelection.EffectiveInterface);
        Assert.Equal(InterfaceKinds.Blue, settings.Load().Interface);

        var unknown = await host.Terminal.ExecuteAsync("interface missing", TestCancellation);
        Assert.Equal("Unknown interface: 'missing'. Use 'blue' or 'enhanced'.", Assert.Single(unknown).Text);
        var usage = await host.Terminal.ExecuteAsync("interface blue extra", TestCancellation);
        Assert.Equal("Usage: interface [blue|enhanced]", Assert.Single(usage).Text);
    }

    private static async Task<IReadOnlyList<string>> CandidatesAsync(
        TerminalTestHost host,
        string command,
        int argumentIndex = 0,
        string token = "",
        params string[] preceding)
    {
        var descriptor = host.Catalog.FindAvailable(command);
        Assert.NotNull(descriptor);
        return await descriptor.GetArgumentCandidatesAsync(
            host.Context,
            preceding,
            argumentIndex,
            token,
            TestCancellation);
    }
}
