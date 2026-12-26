using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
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
    public async Task ExecuteAsync_Hardware_IsUnlockedByReadingAdvertThenListsBuysAndRejects()
    {
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: NullByte.Core.Gameplay.ProgressionMode.Tutorial,
            initialUnlocks: TestSetup.Starter.Content.Unlocks
                .Select(unlock => unlock.Id)
                .Where(id => !string.Equals(id, UnlockIds.HardwareCommand, StringComparison.Ordinal))
                .ToArray());

        var locked = await host.Terminal.ExecuteAsync("hardware", TestCancellation);
        Assert.Equal(
            "Unknown command 'hardware'. Type 'help' for available commands.",
            Assert.Single(locked).Text);
        Assert.DoesNotContain("hardware", host.Catalog.GetCompletionCommandNames());
        var lockedHelp = await host.Terminal.ExecuteAsync("help", TestCancellation);
        Assert.DoesNotContain(lockedHelp, entry => entry.Text.Contains("hardware [buy", StringComparison.Ordinal));

        var unlocked = new TaskCompletionSource<UnlockGranted>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = host.Game.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is UnlockGranted { UnlockId: UnlockIds.HardwareCommand } granted)
                unlocked.TrySetResult(granted);
        });

        var scan = await host.Terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scan, entry => entry.Text.Contains("Newly discovered", StringComparison.Ordinal));
        var connected = await host.Terminal.ExecuteAsync("connect n00dles", TestCancellation);
        Assert.Equal("Connected to n00dles.", Assert.Single(connected).Text);
        var read = await host.Terminal.ExecuteAsync("cat advert/new-cyberdeck.msg", TestCancellation);
        Assert.Contains(read, entry => entry.Text.Contains("Kestrel-IX", StringComparison.Ordinal));
        await unlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.Contains("hardware", host.Catalog.GetCompletionCommandNames());
        var unlockedHelp = await host.Terminal.ExecuteAsync("help", TestCancellation);
        Assert.Contains(unlockedHelp, entry => entry.Text.Contains("hardware [buy", StringComparison.Ordinal));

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
    public async Task ExecuteAsync_Interface_IsUnlockedByKestrelIxThenListsAndSwitchesWithPersistedPreference()
    {
        using var directory = new TemporaryDirectory();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        var settings = new SettingsService(settingsPath);
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            useSession: true,
            settings: settings,
            setup: TestSetup.Starter with
            {
                RandomSeed = 0,
                Mode = NullByte.Core.Gameplay.ProgressionMode.Freeplay
            });
        Assert.NotNull(host.InterfaceSelection);
        var selection = host.InterfaceSelection!;
        var unlocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnSelectionChanged()
        {
            if (selection.IsEnhancedUnlocked)
                unlocked.TrySetResult();
        }
        selection.Changed += OnSelectionChanged;

        try
        {
            var locked = await host.Terminal.ExecuteAsync("interface", TestCancellation);
            Assert.Equal(
                "Unknown command 'interface'. Type 'help' for available commands.",
                Assert.Single(locked).Text);
            Assert.Null(host.Catalog.FindAvailable("interface"));
            Assert.DoesNotContain("interface", host.Catalog.GetCompletionCommandNames());
            var lockedHelp = await host.Terminal.ExecuteAsync("help", TestCancellation);
            Assert.DoesNotContain(lockedHelp, entry => entry.Text.Contains("interface [classic|enhanced]", StringComparison.Ordinal));

            await host.Game.SendAsync(new EarnMoneyCommand(250_000m), Actor.Terminal, TestCancellation);
            var bought = await host.Terminal.ExecuteAsync("hardware buy kestrel-ix", TestCancellation);
            Assert.Equal("Bought Kestrel-IX for $250,000.", Assert.Single(bought).Text);
            await unlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
            Assert.True(selection.IsEnhancedUnlocked);
            Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
            Assert.NotNull(host.Catalog.FindAvailable("interface"));
            Assert.Contains("interface", host.Catalog.GetCompletionCommandNames());

            var listed = await host.Terminal.ExecuteAsync("interface", TestCancellation);
            Assert.Contains(listed, entry => entry.Text.Contains("classic — Classic (current)", StringComparison.Ordinal));
            Assert.Contains(listed, entry => entry.Text.Contains("enhanced — Enhanced (available)", StringComparison.Ordinal));
            Assert.Equal(["classic", "enhanced"], await CandidatesAsync(host, "interface"));

            var switched = await host.Terminal.ExecuteAsync("interface ENHANCED", TestCancellation);
            var switchedEntry = Assert.Single(switched);
            Assert.Equal(TerminalEntryKind.System, switchedEntry.Kind);
            Assert.Equal("Interface set to Enhanced.", switchedEntry.Text);
            Assert.Equal(InterfaceKind.Enhanced, selection.EffectiveInterface);
            Assert.Equal(InterfaceKinds.Enhanced, settings.Load().Interface);

            var back = await host.Terminal.ExecuteAsync("interface classic", TestCancellation);
            Assert.Equal("Interface set to Classic.", Assert.Single(back).Text);
            Assert.Equal(InterfaceKind.Classic, selection.EffectiveInterface);
            Assert.Equal(InterfaceKinds.Classic, settings.Load().Interface);

            var unknown = await host.Terminal.ExecuteAsync("interface missing", TestCancellation);
            Assert.Equal("Unknown interface: 'missing'. Use 'classic' or 'enhanced'.", Assert.Single(unknown).Text);
            var usage = await host.Terminal.ExecuteAsync("interface classic extra", TestCancellation);
            Assert.Equal("Usage: interface [classic|enhanced]", Assert.Single(usage).Text);
        }
        finally
        {
            selection.Changed -= OnSelectionChanged;
        }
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
