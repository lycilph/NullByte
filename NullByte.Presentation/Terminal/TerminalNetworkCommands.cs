using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Presentation.Terminal;

public sealed class TerminalNetworkCommands
{
    private readonly IGame game;

    public TerminalNetworkCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public async Task<IReadOnlyList<TerminalEntry>> ScanAsync(CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(new ScanCommand(), Actor.Terminal, cancellationToken);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Scan failed.")];

        var scan = result.Value!;
        var neighbors = scan.Neighbors.IsDefaultOrEmpty ? "none" : string.Join(", ", scan.Neighbors);
        var entries = new List<TerminalEntry>
        {
            new($"Neighbors of {scan.CurrentServer}: {neighbors}", TerminalEntryKind.Output)
        };
        if (!scan.NewlyDiscovered.IsDefaultOrEmpty)
            entries.Add(new($"Newly discovered: {string.Join(", ", scan.NewlyDiscovered)}", TerminalEntryKind.System));
        else
            entries.Add(new("No new servers discovered.", TerminalEntryKind.System));
        return entries;
    }

    public async Task<IReadOnlyList<TerminalEntry>> ConnectAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: connect <server>")];

        var result = await game.SendAsync(new ConnectCommand(arguments[1]), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Connected to {result.Value}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Connection failed.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> HomeAsync(CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(new HomeCommand(), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Returned to {result.Value}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to return home.")];
    }
}
