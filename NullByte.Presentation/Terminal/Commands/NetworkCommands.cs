using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class NetworkCommands
{
    private readonly IGame game;
    private readonly OperationWaiter operationWaiter;

    public NetworkCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
        operationWaiter = new OperationWaiter(game);
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "scan",
            "  scan                 Discover servers connected to the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.NetworkScan),
            (_, cancellationToken) => ScanAsync(cancellationToken)),
        new(
            "analyze",
            "  analyze [server]     Analyze a discovered server (2s)",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.NetworkAnalyze),
            AnalyzeAsync,
            [new TerminalArgumentCompletion(components.DiscoveredServers)]),
        new(
            "connect",
            "  connect <server>     Connect to a discovered adjacent server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.NetworkConnect),
            ConnectAsync,
            [new TerminalArgumentCompletion(components.ServerAdjacency)]),
        new(
            "home",
            "  home                 Return to the home server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.NetworkConnect),
            (_, cancellationToken) => HomeAsync(cancellationToken)),
        new(
            "nuke",
            "  nuke                 Gain root access on the current server when enough ports are open",
            IsNukeAvailable,
            NukeAsync)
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

    public async Task<IReadOnlyList<TerminalEntry>> AnalyzeAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [TerminalFormat.Error("Usage: analyze [server]")];
        if (arguments.Count == 2 && string.IsNullOrWhiteSpace(arguments[1]))
            return [TerminalFormat.Error("Usage: analyze [server]")];

        cancellationToken.ThrowIfCancellationRequested();
        string? hostname = arguments.Count == 2 ? arguments[1] : null;
        var outcome = await operationWaiter
            .WaitAsync(Actor.Terminal, new AnalyzeCommand(hostname), cancellationToken)
            .ConfigureAwait(false);
        return outcome switch
        {
            OperationWaitOutcome<AnalyzeStartResult>.Rejected rejected =>
                [TerminalFormat.Error(rejected.Message ?? "Analysis failed to start.")],
            OperationWaitOutcome<AnalyzeStartResult>.Completed completed =>
                FormatAnalysis(((AnalyzeCompleted)completed.Event).Result),
            OperationWaitOutcome<AnalyzeStartResult>.Canceled canceled =>
                [TerminalFormat.OperationCanceled(canceled.Event)],
            _ => []
        };
    }

    private static IReadOnlyList<TerminalEntry> FormatAnalysis(AnalyzeResult result)
    {
        var entries = new List<TerminalEntry>
        {
            new($"Server: {result.Hostname}", TerminalEntryKind.Output),
            new($"Root access: {(result.HasRootAccess ? "Yes" : "No")}", TerminalEntryKind.Output),
            new($"Backdoor: {(result.HasBackdoor ? "Installed" : "Not installed")}", TerminalEntryKind.Output),
            new($"Ports [required {result.RequiredPorts}]:", TerminalEntryKind.Output)
        };

        if (result.Ports.IsDefaultOrEmpty)
        {
            entries.Add(new("  none", TerminalEntryKind.Output));
        }
        else
        {
            foreach (var port in result.Ports)
            {
                entries.Add(new(
                    $"  {port.Port.ToString().ToLowerInvariant()}: {(port.IsOpen ? "Open" : "Closed")}",
                    TerminalEntryKind.Output));
            }
        }

        entries.Add(new(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Money: ${result.Money:N0} / ${result.MaximumMoney:N0}"),
            TerminalEntryKind.Output));
        entries.Add(new(
            string.Create(
                CultureInfo.InvariantCulture,
                $"Security: {result.Security:0.00} / {result.MinimumSecurity:0.00}"),
            TerminalEntryKind.Output));
        entries.Add(new($"Hacking level required: {result.RequiredHackingLevel}", TerminalEntryKind.Output));
        entries.Add(new(
            string.Create(CultureInfo.InvariantCulture, $"Growth: {result.GrowthParameter:0.00}"),
            TerminalEntryKind.Output));
        entries.Add(new(
            string.Create(CultureInfo.InvariantCulture, $"Base difficulty: {result.BaseDifficulty:0.00}"),
            TerminalEntryKind.Output));
        entries.Add(new(
            string.Create(CultureInfo.InvariantCulture, $"RAM: {result.RamGb:0.00} GB"),
            TerminalEntryKind.Output));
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

    public async Task<IReadOnlyList<TerminalEntry>> NukeAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: nuke")];

        var result = await game.SendAsync(new NukeCommand(), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Root access granted on {result.Value!.Hostname}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to gain root access.")];
    }

    private bool IsNukeAvailable() =>
        TerminalCapabilities.IsUnlocked(game, UnlockIds.ServerRootAccess) &&
        TerminalCapabilities.IsUnlocked(game, UnlockIds.ActionNuke);
}
