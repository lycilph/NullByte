using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class ProgramCommands
{
    private readonly IGame game;

    public ProgramCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "programs",
            "  programs [buy <program>] List programs or purchase one",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.HostControls),
            ProgramsAsync,
            [
                new TerminalArgumentCompletion(components.ProgramSubcommands),
                new TerminalArgumentCompletion(
                    components.ProgramIds,
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "buy", StringComparison.OrdinalIgnoreCase))
            ]),
        new(
            "openport",
            "  openport <port>      Open a supported port using an owned program",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ServerRootAccess),
            OpenPortAsync,
            [new TerminalArgumentCompletion(components.ServerPorts)])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ProgramsAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListAsync(cancellationToken).ConfigureAwait(false);

        if (string.Equals(arguments[1], "buy", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Count != 3)
                return [TerminalFormat.Error("Usage: programs buy <program>")];
            return await BuyAsync(arguments[2], cancellationToken).ConfigureAwait(false);
        }

        return [TerminalFormat.Error("Usage: programs [buy <program>]")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> OpenPortAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: openport <port>")];

        var portName = arguments[1];
        if (!Enum.GetNames<ServerPort>().Any(name =>
                string.Equals(name, portName, StringComparison.OrdinalIgnoreCase)))
        {
            return [TerminalFormat.Error($"Unknown server port '{portName}'.")];
        }

        var port = Enum.Parse<ServerPort>(portName, ignoreCase: true);
        var result = await game.SendAsync(
            new OpenServerPortCommand(port),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to open the port.")];

        var opened = result.Value!;
        return
        [
            new TerminalEntry(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Opened {opened.Port.ToString().ToLowerInvariant()} on {opened.Hostname} ({opened.OpenedPorts}/{opened.RequiredPorts} required ports)."),
                TerminalEntryKind.Output)
        ];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetProgramCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var lines = new List<TerminalEntry> { new("Programs:", TerminalEntryKind.System) };
        if (catalog.Offers.IsDefaultOrEmpty)
        {
            lines.Add(new TerminalEntry("  none", TerminalEntryKind.Output));
            return lines;
        }

        foreach (var offer in catalog.Offers)
        {
            lines.Add(new TerminalEntry(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"  {offer.Name} ({offer.Id}) — ${offer.Price:N0} · {AvailabilityText(offer.Availability)}"),
                TerminalEntryKind.Output));
            lines.Add(new TerminalEntry($"    {offer.Description}", TerminalEntryKind.Output));
            lines.Add(new TerminalEntry(
                $"    Effects: {string.Join(", ", offer.Effects.Select(EffectText))}",
                TerminalEntryKind.Output));
        }

        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> BuyAsync(
        string requested,
        CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetProgramCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var offer = catalog.Offers.FirstOrDefault(item =>
            string.Equals(item.Id, requested, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(item.Name, requested, StringComparison.OrdinalIgnoreCase));
        if (offer is null)
            return [TerminalFormat.Error($"Unknown program: '{requested}'.")];

        var result = await game.SendAsync(
            new PurchaseProgramCommand(offer.Id),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to purchase the program.")];

        return
        [
            new TerminalEntry(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Bought {offer.Name} for ${result.Value!.Price:N0}."),
                TerminalEntryKind.Output)
        ];
    }

    private static string AvailabilityText(ProgramAvailability availability) => availability switch
    {
        ProgramAvailability.Available => "available",
        ProgramAvailability.AlreadyOwned => "owned",
        ProgramAvailability.InsufficientFunds => "insufficient funds",
        _ => availability.ToString()
    };

    private static string EffectText(ProgramEffect effect) => effect switch
    {
        OpenServerPortEffect open => $"Opens {open.Port.ToString().ToLowerInvariant()} port",
        GrantUnlockEffect grant => $"Grants {grant.UnlockId}",
        _ => effect.ToString() ?? string.Empty
    };
}
