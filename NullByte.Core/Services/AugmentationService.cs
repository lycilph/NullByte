using DebuggerDisplayAttribute = System.Diagnostics.DebuggerDisplayAttribute;

using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Formulas;

namespace NullByte.Core.Services;

/// <summary>Whether the player can buy an augmentation from a faction right now, and if not, why.</summary>
public enum AugmentationAvailability
{
    Available,
    AlreadyOwned,
    MissingPrerequisites,
    NeedsReputation,
    NeedsMoney
}

/// <summary>An augmentation a faction sells, with what it costs the player now.</summary>
public sealed record AugmentationOffer(
    AugmentationDefinition Augmentation,
    string Faction,
    double Price,
    double Reputation,
    AugmentationAvailability Availability);

/// <summary>
/// Sells augmentations. A bought augmentation is queued: it does nothing until it is installed.
/// </summary>
/// <remarks>
/// Like the other services this is intended to be used on the game thread.
/// </remarks>
[DebuggerDisplay("Queued: {State.Queued.Count}, Installed: {State.InstalledCount}")]
public sealed class AugmentationService
{
    private readonly GameState gameState;
    private readonly AugmentationCatalog catalog;
    private readonly ProgressionFormulas progression;

    public AugmentationService(GameState gameState, AugmentationCatalog catalog, ProgressionFormulas progression)
    {
        this.gameState = gameState ?? throw new ArgumentNullException(nameof(gameState));
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.progression = progression ?? throw new ArgumentNullException(nameof(progression));
    }

    /// <summary>Raised on the game thread when the player has bought an augmentation. Handlers must not throw.</summary>
    public event Action<string>? AugmentationPurchased;

    public AugmentationCatalog Catalog => catalog;

    public AugmentationState State => gameState.Augmentations;

    /// <summary>
    /// Lists what a faction sells. Without a faction, lists what every faction the player has joined sells,
    /// once for each augmentation (from the faction the player has the most reputation with).
    /// </summary>
    public IReadOnlyList<AugmentationOffer> GetOffers(string? factionName = null)
    {
        var factions = factionName is null
            ? gameState.Factions.Joined.ToList()
            : [factionName];

        var offers = new List<AugmentationOffer>();

        foreach (var augmentation in catalog.Augmentations)
        {
            var sellers = factions
                .Where(faction => IsSoldBy(augmentation, faction))
                .OrderByDescending(faction => gameState.Factions.GetReputation(faction))
                .ThenBy(faction => faction, StringComparer.Ordinal)
                .ToList();

            if (sellers.Count == 0)
                continue;

            offers.Add(CreateOffer(augmentation, sellers[0]));
        }

        return offers;
    }

    /// <summary>Gets what an augmentation costs the player now, whoever sells it.</summary>
    public double GetPrice(AugmentationDefinition augmentation)
    {
        ArgumentNullException.ThrowIfNull(augmentation);

        return progression.CalculateAugmentationPrice(
            augmentation, gameState.Augmentations.Queued.Count, OwnedLevels(augmentation));
    }

    /// <summary>Gets the reputation with the selling faction that an augmentation asks for now.</summary>
    public double GetReputationRequirement(AugmentationDefinition augmentation)
    {
        ArgumentNullException.ThrowIfNull(augmentation);

        return progression.CalculateAugmentationReputation(augmentation, OwnedLevels(augmentation));
    }

    /// <summary>Buys an augmentation from a faction the player has joined.</summary>
    /// <param name="augmentationName">The augmentation to buy.</param>
    /// <param name="factionName">The faction to buy it from. Without one, the joined faction with the most reputation that sells it.</param>
    public ProgressionActionResult Purchase(string augmentationName, string? factionName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(augmentationName);

        if (!catalog.TryGet(augmentationName, out var augmentation))
            return ProgressionActionResult.Failed($"Unknown augmentation '{augmentationName}'.");

        string seller;

        if (factionName is not null)
        {
            if (!gameState.Factions.IsJoined(factionName))
                return ProgressionActionResult.Failed($"You are not a member of {factionName}.");

            if (!IsSoldBy(augmentation, factionName))
                return ProgressionActionResult.Failed($"{factionName} does not sell {augmentation.Name}.");

            seller = factionName;
        }
        else
        {
            var found = gameState.Factions.Joined
                .Where(faction => IsSoldBy(augmentation, faction))
                .OrderByDescending(faction => gameState.Factions.GetReputation(faction))
                .ThenBy(faction => faction, StringComparer.Ordinal)
                .FirstOrDefault();

            if (found is null)
                return ProgressionActionResult.Failed($"None of your factions sells {augmentation.Name}.");

            seller = found;
        }

        var offer = CreateOffer(augmentation, seller);

        switch (offer.Availability)
        {
            case AugmentationAvailability.AlreadyOwned:
                return ProgressionActionResult.Failed($"You already have {augmentation.Name}.");

            case AugmentationAvailability.MissingPrerequisites:
                var missing = augmentation.Prerequisites.Where(p => !HasOrQueued(p));
                return ProgressionActionResult.Failed($"{augmentation.Name} needs {string.Join(", ", missing)} first.");

            case AugmentationAvailability.NeedsReputation:
                return ProgressionActionResult.Failed(
                    $"{augmentation.Name} needs {offer.Reputation:N0} reputation with {seller} (you have {gameState.Factions.GetReputation(seller):N0}).");

            case AugmentationAvailability.NeedsMoney:
                return ProgressionActionResult.Failed($"{augmentation.Name} costs ${offer.Price:N0}.");
        }

        if (!gameState.Player.TrySpendMoney(offer.Price))
            return ProgressionActionResult.Failed($"{augmentation.Name} costs ${offer.Price:N0}.");

        gameState.Augmentations.Queue(augmentation.Name);
        AugmentationPurchased?.Invoke(augmentation.Name);

        return ProgressionActionResult.Ok(
            $"Bought {augmentation.Name} for ${offer.Price:N0}. It takes effect when you install your augmentations.");
    }

    private AugmentationOffer CreateOffer(AugmentationDefinition augmentation, string faction)
    {
        var ownedLevels = OwnedLevels(augmentation);

        var price = GetPrice(augmentation);
        var reputation = GetReputationRequirement(augmentation);

        var availability =
            !augmentation.Repeatable && ownedLevels > 0 ? AugmentationAvailability.AlreadyOwned
            : !augmentation.Prerequisites.All(HasOrQueued) ? AugmentationAvailability.MissingPrerequisites
            : gameState.Factions.GetReputation(faction) < reputation ? AugmentationAvailability.NeedsReputation
            : gameState.Player.Money < price ? AugmentationAvailability.NeedsMoney
            : AugmentationAvailability.Available;

        return new AugmentationOffer(augmentation, faction, price, reputation, availability);
    }

    private int OwnedLevels(AugmentationDefinition augmentation)
        => gameState.Augmentations.GetInstalledLevel(augmentation.Name)
           + gameState.Augmentations.GetQueuedCount(augmentation.Name);

    private bool HasOrQueued(string augmentation)
        => gameState.Augmentations.IsInstalled(augmentation) || gameState.Augmentations.GetQueuedCount(augmentation) > 0;

    private bool IsSoldBy(AugmentationDefinition augmentation, string faction)
        => gameState.Factions.IsJoined(faction)
           && (augmentation.Repeatable || augmentation.Factions.Contains(faction, StringComparer.OrdinalIgnoreCase));
}
