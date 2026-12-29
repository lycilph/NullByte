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
        using var host = TerminalTestHost.Create();

        Assert.Equal(
            [
                "help", "exit", "status", "reset", "clear", "cls", "scan", "analyze", "connect", "home", "nuke",
                "hack", "grow", "weaken", "backdoor", "cancel", "ops",
                "programs", "openport",
                "study", "train", "company", "crime", "focus", "activity", "stop",
                "ls", "cd", "pwd", "cat", "mkdir", "rm", "write", "edit", "rmdir", "mv", "copy", "cp", "scp",
                "run", "mem", "free", "ps", "kill", "killall",
                "journal", "guide", "system",
                "factions", "augmentations", "install", "hardware", "botnet", "cloud", "interface",
                "save", "load", "speed", "pause", "resume"
            ],
            host.Catalog.Commands.Select(command => command.Name));
    }

    [Fact]
    public async Task RenderHelp_WhenAllCommandsUnlocked_RendersCurrentWordingInAlphabeticalOrder()
    {
        using var host = TerminalTestHost.Create();
        await host.Game.SendAsync(new EarnMoneyCommand(250_000m), Actor.Terminal, TestCancellation);
        await host.Terminal.ExecuteAsync("hardware buy kestrel-ix", TestCancellation);

        var entries = host.Catalog.RenderHelp();

        Assert.Equal(
            [
                "Available commands:",
                "  activity             Show the active activity",
                "  analyze [server]     Analyze a discovered server (2s)",
                "  augmentations        List installed, queued and available augmentations",
                "  backdoor             Install a timed backdoor on the current server",
                "  botnet [buy | upgrade <node> <level|ram|cores>] Manage passive-income nodes",
                "  cancel [id]          Cancel one owned operation, or all when no id is given",
                "  cat <path>           Print a file",
                "  cd [path]            Change the working directory",
                "  clear, cls           Clear the terminal",
                "  cloud [buy <hostname> <ramGb> | upgrade <hostname> | rename <hostname> <newHostname>] Manage cloud servers",
                "  company [apply|work] [company] [career]  List companies or work for one",
                "  connect <server>     Connect to a discovered adjacent server",
                "  copy, cp <source> <destination>  Copy a file",
                "  crime [crime]        List crimes or start one",
                "  exit                 Close the game gracefully",
                "  factions             Show factions, invitations and standing",
                "  focus                Return the active activity to focused mode",
                "  free                 Show memory usage on the current server",
                "  grow [threads]       Start a timed grow against the current server",
                "  guide                Show journal guide entries from unlocked features",
                "  hack [threads]       Start a timed hack against the current server",
                "  hardware [buy <hardware>] List hardware upgrades or purchase one",
                "  help                 Show this help",
                "  home                 Return to the home server",
                "  install              Install queued augmentations and start a new run",
                "  interface [classic|enhanced] List or switch the presentation interface",
                "  journal [guide]      Show narrative entries and mark them seen",
                "  kill <pid>           Stop a running script process",
                "  killall              Stop all running scripts",
                "  load [slot]          Load the game from a slot (default: default)",
                "  ls [path]            List a directory",
                "  mem <filename> [-t <threads>]  Show the RAM required to run a script",
                "  mkdir <path>         Create a directory",
                "  mv <source> <destination>  Move or rename a file or directory",
                "  nuke                 Gain root access on the current server when enough ports are open",
                "  openport <port>      Open a supported port using an owned program",
                "  ops                  List active operations",
                "  pause / resume       Pause or resume the simulation",
                "  programs [buy <program>] List programs or purchase one",
                "  ps                   List running scripts on the current server",
                "  pwd                  Print the working directory",
                "  reset <mode> [--confirm]  Start a new Tutorial or Freeplay game",
                "  rm [-r] <path>       Delete a file or directory",
                "  rmdir <path>         Delete an empty directory",
                "  run <filename> [-t <threads>] [args...]  Run a C# script from the current server",
                "  save [slot]          Save the game to a slot (default: default)",
                "  scan                 Discover servers connected to the current server",
                "  scp <file...> <hostname>  Copy files to a server",
                "  speed <multiplier>   Set simulation speed (0.1 to 100)",
                "  status               Show player, location and operation summary",
                "  stop                 Stop the active activity",
                "  study [course] [facility]  List university courses or start one",
                "  system [entry | reply <reply> | close]  Open the SYSTEM channel",
                "  train [course] [facility]  List gym courses or start one",
                "  weaken [threads]     Start a timed weaken against the current server",
                "  write <path> [text]  Create or replace a file"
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
