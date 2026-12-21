using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Progression;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class NetworkCommands
{
    private readonly IGame game;

    public NetworkCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "scan",
            "  scan                 Discover servers connected to the current server",
            static () => true,
            (_, cancellationToken) => ScanAsync(cancellationToken)),
        new(
            "connect",
            "  connect <server>     Connect to a discovered adjacent server",
            IsConnectAvailable,
            ConnectAsync,
            [new TerminalArgumentCompletion(components.ServerAdjacency)]),
        new(
            "home",
            "  home                 Return to the home server",
            static () => true,
            (_, cancellationToken) => HomeAsync(cancellationToken))
    ];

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

    private bool IsConnectAvailable() =>
        game.Current.Progression.Unlocked.Any(id => string.Equals(id, UnlockIds.RemoteConnect, StringComparison.Ordinal));
}
