using System.Globalization;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay;

public enum AugmentationAvailability { Available, AlreadyOwned, NeedsFactionMembership, MissingPrerequisites, NeedsReputation, NeedsMoney }

public sealed record PurchaseAugmentationCommand(string AugmentationId, string? FactionId = null) : ICommand<string>;

public sealed record AugmentationOfferView(
    string Id, string Name, string Description, string SellerFactionId, decimal Price,
    double ReputationRequired, bool Repeatable, AugmentationAvailability Availability,
    IReadOnlyList<string> Prerequisites, int InstalledLevel, int QueuedCount,
    IReadOnlyDictionary<string, double> Effects);

public sealed class PurchaseAugmentationCommandHandler(AugmentationCatalog catalog, BalanceConfig balance)
    : ICommandHandler<PurchaseAugmentationCommand, string>
{
    public CommandResult<string> Handle(PurchaseAugmentationCommand command, GameState state, CommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.AugmentationId) ||
            !catalog.TryGet(command.AugmentationId, out var augmentation) || augmentation is null)
            return CommandResult<string>.Rejected("augmentation-not-found", "That augmentation does not exist.");

        var seller = ResolveSeller(augmentation, command.FactionId, state);
        if (seller.Error is not null)
            return CommandResult<string>.Rejected(seller.Code!, seller.Error);

        var offer = CreateOffer(augmentation, seller.FactionId!, state);
        switch (offer.Availability)
        {
            case AugmentationAvailability.AlreadyOwned:
                return CommandResult<string>.Rejected("augmentation-already-owned", $"You already own {augmentation.Name}.");
            case AugmentationAvailability.MissingPrerequisites:
                var missing = augmentation.Prerequisites.Where(id => !HasOrQueued(id, state));
                return CommandResult<string>.Rejected("augmentation-prerequisites", $"{augmentation.Name} requires {string.Join(", ", missing)} first.");
            case AugmentationAvailability.NeedsReputation:
                return CommandResult<string>.Rejected("augmentation-reputation-required",
                    $"{augmentation.Name} requires {offer.ReputationRequired:N0} reputation with {seller.FactionId} (you have {state.Factions.GetReputation(seller.FactionId!):N0}).");
            case AugmentationAvailability.NeedsMoney:
                return CommandResult<string>.Rejected("augmentation-insufficient-funds", $"{augmentation.Name} costs ${offer.Price:N0}.");
        }

        if (!state.Player.TrySubtractMoney(offer.Price))
            return CommandResult<string>.Rejected("augmentation-insufficient-funds", $"{augmentation.Name} costs ${offer.Price:N0}.");

        state.Augmentations.Queue(augmentation.Id);
        return CommandResult<string>.Success($"Bought {augmentation.Name} for ${offer.Price:N0}. It takes effect when augmentations are installed.");
    }

    private (string? FactionId, string? Code, string? Error) ResolveSeller(AugmentationDefinition augmentation, string? requestedFaction, GameState state)
    {
        if (!string.IsNullOrWhiteSpace(requestedFaction))
        {
            if (!state.Factions.IsJoined(requestedFaction))
                return (null, "augmentation-faction-membership", $"You are not a member of {requestedFaction}.");
            if (!IsSoldBy(augmentation, requestedFaction))
                return (null, "augmentation-not-sold-by-faction", $"{requestedFaction} does not sell {augmentation.Name}.");
            return (requestedFaction, null, null);
        }

        var seller = state.Factions.Joined.Where(faction => IsSoldBy(augmentation, faction))
            .OrderByDescending(faction => state.Factions.GetReputation(faction))
            .ThenBy(faction => faction, StringComparer.Ordinal).FirstOrDefault();
        return seller is null
            ? (null, "augmentation-no-seller", $"None of your factions sells {augmentation.Name}.")
            : (seller, null, null);
    }

    private AugmentationOfferView CreateOffer(AugmentationDefinition augmentation, string factionId, GameState state)
    {
        var ownedLevels = state.Augmentations.GetInstalledLevel(augmentation.Id) + state.Augmentations.GetQueuedCount(augmentation.Id);
        var repeatableFactor = augmentation.Repeatable ? Math.Pow(balance.RepeatableAugmentationCostGrowth, ownedLevels) : 1.0;
        var priceFactor = ToDecimal(balance.AugmentationPriceMultiplier)
            * DecimalPower(ToDecimal(balance.AugmentationQueuePriceGrowth), state.Augmentations.Queued.Count)
            * (augmentation.Repeatable
                ? DecimalPower(ToDecimal(balance.RepeatableAugmentationCostGrowth), ownedLevels)
                : 1m);
        var price = augmentation.BasePrice * priceFactor;
        var reputation = augmentation.BaseReputation * balance.AugmentationReputationMultiplier * repeatableFactor;
        var sellerReputation = string.IsNullOrWhiteSpace(factionId) ? 0 : state.Factions.GetReputation(factionId);
        var availability = !augmentation.Repeatable && ownedLevels > 0
            ? AugmentationAvailability.AlreadyOwned
            : string.IsNullOrWhiteSpace(factionId) || !state.Factions.IsJoined(factionId)
                ? AugmentationAvailability.NeedsFactionMembership
                : !augmentation.Prerequisites.All(id => HasOrQueued(id, state))
                    ? AugmentationAvailability.MissingPrerequisites
                    : sellerReputation < reputation
                        ? AugmentationAvailability.NeedsReputation
                        : state.Player.Money < price ? AugmentationAvailability.NeedsMoney : AugmentationAvailability.Available;
        return new AugmentationOfferView(augmentation.Id, augmentation.Name, augmentation.Description, factionId,
            price, reputation, augmentation.Repeatable, availability, augmentation.Prerequisites.ToArray(),
            state.Augmentations.GetInstalledLevel(augmentation.Id), state.Augmentations.GetQueuedCount(augmentation.Id),
            augmentation.Effects.ToDictionary(x => x.Key.ToString(), x => x.Value));
    }

    private static decimal ToDecimal(double value) =>
        decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);

    private static decimal DecimalPower(decimal value, int exponent)
    {
        var result = 1m;
        for (var index = 0; index < exponent; index++)
            result *= value;
        return result;
    }

    private static bool HasOrQueued(string id, GameState state) =>
        state.Augmentations.IsInstalled(id) || state.Augmentations.GetQueuedCount(id) > 0;
    private static bool IsSoldBy(AugmentationDefinition augmentation, string factionId) =>
        augmentation.Repeatable || augmentation.FactionIds.Contains(factionId, StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<AugmentationOfferView> GetOffers(AugmentationCatalog catalog, BalanceConfig balance, GameState state)
    {
        var handler = new PurchaseAugmentationCommandHandler(catalog, balance);
        var offers = new List<AugmentationOfferView>();
        foreach (var augmentation in catalog.Augmentations)
        {
            var seller = state.Factions.Joined.Where(faction => IsSoldBy(augmentation, faction))
                .OrderByDescending(faction => state.Factions.GetReputation(faction))
                .ThenBy(faction => faction, StringComparer.Ordinal).FirstOrDefault();
            seller ??= augmentation.Repeatable
                ? string.Empty
                : augmentation.FactionIds.OrderBy(faction => faction, StringComparer.Ordinal).FirstOrDefault() ?? string.Empty;
            offers.Add(handler.CreateOffer(augmentation, seller, state));
        }
        return offers;
    }
}