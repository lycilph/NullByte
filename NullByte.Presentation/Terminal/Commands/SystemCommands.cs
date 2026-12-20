using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Player;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class SystemCommands
{
    private readonly IGame game;

    public SystemCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public static IReadOnlyList<TerminalEntry> Help(bool connectUnlocked)
    {
        var entries = new List<TerminalEntry>
        {
            new("Available commands:", TerminalEntryKind.System),
            new("  help                 Show this help", TerminalEntryKind.Output),
            new("  exit                 Close the game gracefully", TerminalEntryKind.Output),
            new("  status               Show player, location and operation summary", TerminalEntryKind.Output),
            new("  scan                 Discover servers connected to the current server", TerminalEntryKind.Output)
        };
        if (connectUnlocked)
            entries.Add(new("  connect <server>     Connect to a discovered adjacent server", TerminalEntryKind.Output));
        entries.AddRange(
        [
            new("  home                 Return to the home server", TerminalEntryKind.Output),
            new("  hack [threads]       Start a timed hack against the current server", TerminalEntryKind.Output),
            new("  cancel [id]          Cancel one owned operation, or all when no id is given", TerminalEntryKind.Output),
            new("  ops                  List active operations", TerminalEntryKind.Output),
            new("  ls [path]            List a directory", TerminalEntryKind.Output),
            new("  cd [path]            Change the working directory", TerminalEntryKind.Output),
            new("  pwd                  Print the working directory", TerminalEntryKind.Output),
            new("  cat <path>           Print a file", TerminalEntryKind.Output),
            new("  mkdir <path>         Create a directory", TerminalEntryKind.Output),
            new("  rm [-r] <path>       Delete a file or directory", TerminalEntryKind.Output),
            new("  write <path> [text]  Create or replace a file", TerminalEntryKind.Output),
            new("  run <path>           Run a C# script from the current server", TerminalEntryKind.Output),
            new("  journal              Show narrative entries and mark them seen", TerminalEntryKind.Output),
            new("  save [slot]          Save the game to a slot (default: default)", TerminalEntryKind.Output),
            new("  load [slot]          Load the game from a slot (default: default)", TerminalEntryKind.Output),
            new("  speed <multiplier>   Set simulation speed (0.1 to 100)", TerminalEntryKind.Output),
            new("  pause / resume       Pause or resume the simulation", TerminalEntryKind.Output)
        ]);
        return entries;
    }

    public async Task<IReadOnlyList<TerminalEntry>> StatusAsync(CancellationToken cancellationToken)
    {
        var profile = await game.QueryAsync(new GetPlayerProfileQuery(), cancellationToken);
        var operations = game.Current.Operations.Active;

        return
        [
            new($"Money: ${profile.Money.ToString("N2", CultureInfo.InvariantCulture)}", TerminalEntryKind.Output),
            new($"Hacking: level {profile.HackingLevel} ({profile.HackingExperience.ToString("0.0", CultureInfo.InvariantCulture)} XP)", TerminalEntryKind.Output),
            new($"Location: {TerminalFormat.Location(profile.CurrentServer, profile.CurrentDirectory)}", TerminalEntryKind.Output),
            new($"Discovered servers: {profile.DiscoveredServers.Length}", TerminalEntryKind.Output),
            new($"Active operations: {operations.Length}", TerminalEntryKind.Output)
        ];
    }
}
