using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class AugmentationCommands
{
    private readonly IGame game;
    private readonly ScriptRunner scripts;

    public AugmentationCommands(IGame game, ScriptRunner scripts)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "augmentations",
            "  augmentations        List installed, queued and available augmentations",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.AugmentationsInspect),
            ExecuteAsync,
            [
                new TerminalArgumentCompletion(components.AugmentationSubcommands),
                new TerminalArgumentCompletion(
                    components.AugmentationIds,
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "buy", StringComparison.OrdinalIgnoreCase)),
                new TerminalArgumentCompletion(
                    components.FactionIds,
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "buy", StringComparison.OrdinalIgnoreCase))
            ]),
        new(
            "install",
            "  install              Install queued augmentations and start a new run",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.PrestigeInstall),
            InstallAsync)
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListAsync(cancellationToken).ConfigureAwait(false);
        if (arguments.Count >= 2 &&
            string.Equals(arguments[1], "buy", StringComparison.OrdinalIgnoreCase))
        {
            return await BuyAsync(arguments, cancellationToken).ConfigureAwait(false);
        }

        return [TerminalFormat.Error("Usage: augmentations [buy <augmentation> [faction]]")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> InstallAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: install")];

        var catalog = await game.QueryAsync(new GetAugmentationCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        if (catalog.Queued.IsDefaultOrEmpty)
            return [TerminalFormat.Error("No augmentations are queued for installation.")];

        await scripts.CancelAllAsync().ConfigureAwait(false);

        var result = await game.SendAsync(new InstallAugmentationsCommand(), Actor.Terminal, cancellationToken)
            .ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to install augmentations.")];

        var installedCatalog = await game.QueryAsync(new GetAugmentationCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        var names = result.Value!.Installed
            .Select(id => installedCatalog.Offers.FirstOrDefault(offer =>
                string.Equals(offer.Id, id, StringComparison.OrdinalIgnoreCase))?.Name ?? id)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return
        [
            new TerminalEntry($"Installed {string.Join(", ", names)}.", TerminalEntryKind.Output),
            new TerminalEntry("A new run has started.", TerminalEntryKind.System)
        ];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListAsync(CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetAugmentationCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var nameById = catalog.Offers
            .Where(offer => offer is not null)
            .ToDictionary(offer => offer.Id, offer => offer.Name, StringComparer.OrdinalIgnoreCase);
        var lines = new List<TerminalEntry> { new("Installed:", TerminalEntryKind.System) };
        if (catalog.Installed.IsDefaultOrEmpty)
        {
            lines.Add(new TerminalEntry("  none", TerminalEntryKind.Output));
        }
        else
        {
            foreach (var installed in catalog.Installed)
            {
                var name = nameById.GetValueOrDefault(installed.Id, installed.Id);
                lines.Add(new TerminalEntry(
                    installed.Level > 1 ? $"  {name} (level {installed.Level})" : $"  {name}",
                    TerminalEntryKind.Output));
            }
        }

        lines.Add(new TerminalEntry("Queued for installation:", TerminalEntryKind.System));
        if (catalog.Queued.IsDefaultOrEmpty)
        {
            lines.Add(new TerminalEntry("  none", TerminalEntryKind.Output));
        }
        else
        {
            foreach (var id in catalog.Queued)
                lines.Add(new TerminalEntry($"  {nameById.GetValueOrDefault(id, id)}", TerminalEntryKind.Output));
        }

        lines.Add(new TerminalEntry("For sale:", TerminalEntryKind.System));
        var offers = catalog.Offers
            .Where(offer => offer.Availability != AugmentationAvailability.AlreadyOwned)
            .ToArray();
        if (offers.Length == 0)
        {
            lines.Add(new TerminalEntry("  none", TerminalEntryKind.Output));
            return lines;
        }

        var factions = await game.QueryAsync(new GetFactionsQuery(), cancellationToken).ConfigureAwait(false);
        var factionName = factions.Factions
            .Where(faction => faction is not null)
            .ToDictionary(faction => faction.Id, faction => faction.Name, StringComparer.OrdinalIgnoreCase);
        foreach (var offer in offers)
        {
            var seller = string.IsNullOrWhiteSpace(offer.SellerFactionId)
                ? "any faction"
                : factionName.GetValueOrDefault(offer.SellerFactionId, offer.SellerFactionId);
            lines.Add(new TerminalEntry(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"  {offer.Name} ({offer.Id}) — ${offer.Price:N0}, {offer.ReputationRequired:N0} rep with {seller}, {AvailabilityText(offer.Availability)}"),
                TerminalEntryKind.Output));
            var effects = string.Join(
                ", ",
                offer.Effects.Select(effect =>
                    string.Create(CultureInfo.InvariantCulture, $"{effect.Modifier} x{effect.Multiplier:0.##}")));
            lines.Add(new TerminalEntry($"    Effects: {effects}", TerminalEntryKind.Output));
            if (!offer.Prerequisites.IsDefaultOrEmpty)
            {
                lines.Add(new TerminalEntry(
                    $"    Requires: {string.Join(", ", offer.Prerequisites)}",
                    TerminalEntryKind.Output));
            }
        }

        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> BuyAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count is < 3 or > 4)
            return [TerminalFormat.Error("Usage: augmentations buy <augmentation> [faction]")];

        var catalog = await game.QueryAsync(new GetAugmentationCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var offer = catalog.Offers.FirstOrDefault(item =>
            string.Equals(item.Id, arguments[2], StringComparison.OrdinalIgnoreCase) ||
            string.Equals(item.Name, arguments[2], StringComparison.OrdinalIgnoreCase));
        if (offer is null)
            return [TerminalFormat.Error($"Unknown augmentation: '{arguments[2]}'.")];

        string? factionId = null;
        if (arguments.Count == 4)
        {
            var factions = await game.QueryAsync(new GetFactionsQuery(), cancellationToken).ConfigureAwait(false);
            var faction = factions.Factions.FirstOrDefault(item =>
                string.Equals(item.Id, arguments[3], StringComparison.OrdinalIgnoreCase) ||
                string.Equals(item.Name, arguments[3], StringComparison.OrdinalIgnoreCase));
            if (faction is null)
                return [TerminalFormat.Error($"Unknown faction: '{arguments[3]}'.")];
            factionId = faction.Id;
        }

        var result = await game.SendAsync(
            new PurchaseAugmentationCommand(offer.Id, factionId),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "Unable to purchase the augmentation.")];

        return
        [
            new TerminalEntry(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Bought {offer.Name} for ${result.Value!.Price:N0}. It takes effect when augmentations are installed."),
                TerminalEntryKind.Output)
        ];
    }

    private static string AvailabilityText(AugmentationAvailability availability) => availability switch
    {
        AugmentationAvailability.Available => "available",
        AugmentationAvailability.AlreadyOwned => "owned",
        AugmentationAvailability.NeedsFactionMembership => "join a selling faction",
        AugmentationAvailability.MissingPrerequisites => "needs prerequisites",
        AugmentationAvailability.NeedsReputation => "needs reputation",
        AugmentationAvailability.NeedsMoney => "cannot afford",
        _ => availability.ToString()
    };
}
