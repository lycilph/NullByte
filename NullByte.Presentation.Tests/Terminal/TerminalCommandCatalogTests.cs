using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class TerminalCommandCatalogTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Create_ContainsAllTerminalCommandsInHelpOrder()
    {
        using var host = TerminalTestHost.Create(setup: TestSetup.Starter with
        {
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.RemoteConnect, UnlockIds.ActionNuke]
        });

        Assert.Equal(
            [
                "help", "exit", "status", "scan", "analyze", "connect", "home", "nuke",
                "hack", "grow", "weaken", "backdoor", "cancel", "ops",
                "programs", "openport",
                "study", "train", "company", "crime", "focus", "activity", "stop",
                "ls", "cd", "pwd", "cat", "mkdir", "rm", "write", "run", "journal", "guide", "dialogue",
                "factions", "augmentations", "install", "hardware", "botnet", "cloud", "interface",
                "save", "load", "speed", "pause", "resume"
            ],
            host.Catalog.Commands.Select(command => command.Name));
    }

    [Fact]
    public async Task RenderHelp_WhenAllCommandsUnlocked_RendersCurrentWordingAndOrder()
    {
        using var host = TerminalTestHost.Create(
            setup: TestSetup.Starter with
            {
                RandomSeed = 0,
                InitialUnlocks = [UnlockIds.RemoteConnect, UnlockIds.HardwareCommand, UnlockIds.DialogueCommand, UnlockIds.ActionNuke]
            });
        await host.Game.SendAsync(new EarnMoneyCommand(250_000m), Actor.Terminal, TestCancellation);
        await host.Terminal.ExecuteAsync("hardware buy kestrel-ix", TestCancellation);

        var entries = host.Catalog.RenderHelp();

        Assert.Equal(
            [
                "Available commands:",
                "  help                 Show this help",
                "  exit                 Close the game gracefully",
                "  status               Show player, location and operation summary",
                "  scan                 Discover servers connected to the current server",
                "  analyze [server]     Analyze a discovered server (2s)",
                "  connect <server>     Connect to a discovered adjacent server",
                "  home                 Return to the home server",
                "  nuke                 Gain root access on the current server when enough ports are open",
                "  hack [threads]       Start a timed hack against the current server",
                "  grow [threads]       Start a timed grow against the current server",
                "  weaken [threads]     Start a timed weaken against the current server",
                "  backdoor             Install a timed backdoor on the current server",
                "  cancel [id]          Cancel one owned operation, or all when no id is given",
                "  ops                  List active operations",
                "  programs [buy <program>] List programs or purchase one",
                "  openport <port>      Open a supported port using an owned program",
                "  study [course] [facility]  List university courses or start one",
                "  train [course] [facility]  List gym courses or start one",
                "  company [apply|work] [company] [career]  List companies or work for one",
                "  crime [crime]        List crimes or start one",
                "  focus                Return the active activity to focused mode",
                "  activity             Show the active activity",
                "  stop                 Stop the active activity",
                "  ls [path]            List a directory",
                "  cd [path]            Change the working directory",
                "  pwd                  Print the working directory",
                "  cat <path>           Print a file",
                "  mkdir <path>         Create a directory",
                "  rm [-r] <path>       Delete a file or directory",
                "  write <path> [text]  Create or replace a file",
                "  run <path>           Run a C# script from the current server",
                "  journal [guide]      Show narrative entries and mark them seen",
                "  guide                Show journal guide entries from unlocked features",
                "  dialogue [entry [reply|complete]]  Review queued dialogue scenes or choose a reply",
                "  factions             Show factions, invitations and standing",
                "  augmentations        List installed, queued and available augmentations",
                "  install              Install queued augmentations and start a new run",
                "  hardware [buy <hardware>] List hardware upgrades or purchase one",
                "  botnet [buy | upgrade <node> <level|ram|cores>] Manage passive-income nodes",
                "  cloud [buy <hostname> <ramGb> | upgrade <hostname> | rename <hostname> <newHostname>] Manage cloud servers",
                "  interface [classic|enhanced] List or switch the presentation interface",
                "  save [slot]          Save the game to a slot (default: default)",
                "  load [slot]          Load the game from a slot (default: default)",
                "  speed <multiplier>   Set simulation speed (0.1 to 100)",
                "  pause / resume       Pause or resume the simulation"
            ],
            entries.Select(entry => entry.Text));
    }

    [Fact]
    public async Task Catalog_WhenConnectLocked_ExcludesConnectFromHelpAndCompletionButDispatchesUnknown()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: false);

        var help = await host.Terminal.ExecuteAsync("help", TestCancellation);
        var connect = await host.Terminal.ExecuteAsync("connect n00dles", TestCancellation);

        Assert.DoesNotContain(help, entry => entry.Text.Contains("connect <server>", StringComparison.Ordinal));
        Assert.DoesNotContain("connect", host.Catalog.GetCompletionCommandNames());
        var error = Assert.Single(connect);
        Assert.Equal(
            "Unknown command 'connect'. Type 'help' for available commands.",
            error.Text);
    }

    [Fact]
    public async Task Catalog_WhenPersistenceNotConfigured_DispatchesErrorAndExcludesSaveAndLoadFromCompletion()
    {
        using var host = TerminalTestHost.Create(connectUnlocked: true);

        var save = await host.Terminal.ExecuteAsync("save", TestCancellation);
        var load = await host.Terminal.ExecuteAsync("load", TestCancellation);
        var help = host.Catalog.RenderHelp();
        var completionNames = host.Catalog.GetCompletionCommandNames();

        Assert.Equal("Persistence is not configured.", Assert.Single(save).Text);
        Assert.Equal("Persistence is not configured.", Assert.Single(load).Text);
        Assert.Contains(help, entry => entry.Text.Contains("save [slot]", StringComparison.Ordinal));
        Assert.Contains(help, entry => entry.Text.Contains("load [slot]", StringComparison.Ordinal));
        Assert.DoesNotContain("save", completionNames);
        Assert.DoesNotContain("load", completionNames);
    }

    [Fact]
    public void Catalog_WhenPersistenceConfigured_IncludesSaveAndLoadInCompletion()
    {
        using var directory = new TemporaryDirectory();
        var saves = new SaveGameService(
            directory.Path,
            snapshot => throw new InvalidOperationException("Slot listing must not load saves."));
        using var host = TerminalTestHost.Create(connectUnlocked: true, useSession: true, saves: saves);

        var completionNames = host.Catalog.GetCompletionCommandNames();

        Assert.Contains("save", completionNames);
        Assert.Contains("load", completionNames);
    }
}
