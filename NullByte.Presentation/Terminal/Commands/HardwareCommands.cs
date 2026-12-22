using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class HardwareCommands
{
    private readonly IGame game;

    public HardwareCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "hardware",
            "  hardware [buy <hardware>] List hardware upgrades or purchase one",
            IsHardwareAvailable,
            ExecuteAsync,
            [
                new TerminalArgumentCompletion(components.HardwareSubcommands),
                new TerminalArgumentCompletion(
                    components.HardwareIds,
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "buy", StringComparison.OrdinalIgnoreCase))
            ])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListAsync(cancellationToken).ConfigureAwait(false);

        if (string.Equals(arguments[1], "buy", StringComparison.OrdinalIgnoreCase))
        {
            if (arguments.Count != 3)
                return [TerminalFormat.Error("Usage: hardware buy <hardware>")];
            return await BuyAsync(arguments[2], cancellationToken).ConfigureAwait(false);
        }

        return [TerminalFormat.Error("Usage: hardware [buy <hardware>]")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetHardwareCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var lines = new List<TerminalEntry> { new("Hardware:", TerminalEntryKind.System) };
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
                    $"  {offer.Name} ({offer.Id}) — ${offer.Price:N0} · {ScopeText(offer.OwnershipScope)} · {AvailabilityText(offer.Availability)}"),
                TerminalEntryKind.Output));
            lines.Add(new TerminalEntry($"    {offer.Description}", TerminalEntryKind.Output));
            lines.Add(new TerminalEntry(
                $"    Effects: {string.Join(", ", offer.Effects.Select(EffectText))}",
                TerminalEntryKind.Output));
            lines.Add(new TerminalEntry(
                $"    Requires: {(offer.Prerequisites.IsDefaultOrEmpty ? "none" : string.Join(", ", offer.Prerequisites))}",
                TerminalEntryKind.Output));
        }

        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> BuyAsync(
        string requested,
        CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetHardwareCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var offer = catalog.Offers.FirstOrDefault(item =>
            string.Equals(item.Id, requested, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(item.Name, requested, StringComparison.OrdinalIgnoreCase));
        if (offer is null)
            return [TerminalFormat.Error($"Unknown hardware: '{requested}'.")];

        var result = await game.SendAsync(
            new PurchaseHardwareCommand(offer.Id),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to purchase the hardware.")];

        return
        [
            new TerminalEntry(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Bought {offer.Name} for ${result.Value!.Price:N0}."),
                TerminalEntryKind.Output)
        ];
    }

    private bool IsHardwareAvailable() =>
        game.Current.Progression.Unlocked.Any(id =>
            string.Equals(id, UnlockIds.HardwareCommand, StringComparison.Ordinal));

    private static string ScopeText(HardwareOwnershipScope scope) => scope switch
    {
        HardwareOwnershipScope.Permanent => "Permanent",
        HardwareOwnershipScope.Run => "Run-scoped",
        _ => scope.ToString()
    };

    private static string AvailabilityText(HardwareAvailability availability) => availability switch
    {
        HardwareAvailability.Available => "available",
        HardwareAvailability.AlreadyOwned => "owned",
        HardwareAvailability.MissingPrerequisites => "missing prerequisites",
        HardwareAvailability.InsufficientFunds => "unaffordable",
        _ => availability.ToString()
    };

    private static string EffectText(HardwareEffect effect) => effect switch
    {
        UnlockPresentationEffect presentation => $"Presentation unlock: {presentation.FeatureId}",
        GrantProgressionUnlockEffect grant => $"Progression unlock: {grant.UnlockId}",
        _ => effect.ToString() ?? string.Empty
    };
}
