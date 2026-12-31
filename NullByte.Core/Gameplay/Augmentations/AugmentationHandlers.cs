using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

internal static class AugmentationHandlers
{
    public static CommandResult<AugmentationPurchaseResult> Handle(
        PurchaseAugmentationCommand command,
        Actor actor,
        IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(command.AugmentationId))
            return CommandResult<AugmentationPurchaseResult>.Rejected("augmentation-not-found", "That augmentation does not exist.");

        var definition = context.Content.FindAugmentation(command.AugmentationId);
        if (definition is null)
            return CommandResult<AugmentationPurchaseResult>.Rejected("augmentation-not-found", "That augmentation does not exist.");

        var seller = ResolveSeller(context, definition, command.FactionId);
        if (!seller.IsSuccess)
            return CommandResult<AugmentationPurchaseResult>.Rejected(seller.RejectionCode!, seller.Message!);

        var sellerId = seller.Value!;
        var ownedLevels = context.Augmentations.GetInstalledLevel(definition.Id) + context.Augmentations.GetQueuedCount(definition.Id);
        var price = AugmentationFormulas.CalculatePrice(
            definition,
            context.Augmentations.Queued.Length,
            ownedLevels,
            context.Balance);
        var reputationRequired = AugmentationFormulas.CalculateReputationRequirement(definition, ownedLevels, context.Balance);
        var sellerReputation = context.Factions.GetReputation(sellerId);
        var availability = AugmentationFormulas.GetAvailability(
            definition,
            sellerId,
            sellerReputation,
            price,
            reputationRequired,
            context.Player.Money,
            ownedLevels,
            context.Factions,
            context.Augmentations);
        switch (availability)
        {
            case AugmentationAvailability.Available:
                break;
            case AugmentationAvailability.AlreadyOwned:
                return CommandResult<AugmentationPurchaseResult>.Rejected(
                    "augmentation-already-owned",
                    $"You already own {definition.Name}.");
            case AugmentationAvailability.MissingPrerequisites:
                var missing = definition.Prerequisites.Where(id =>
                    !context.Augmentations.IsInstalled(id) && context.Augmentations.GetQueuedCount(id) == 0);
                return CommandResult<AugmentationPurchaseResult>.Rejected(
                    "augmentation-prerequisites",
                    $"{definition.Name} requires {string.Join(", ", missing)} first.");
            case AugmentationAvailability.NeedsReputation:
                return CommandResult<AugmentationPurchaseResult>.Rejected(
                    "augmentation-reputation-required",
                    $"{definition.Name} requires {reputationRequired:N0} reputation with {sellerId}.");
            case AugmentationAvailability.NeedsMoney:
                return CommandResult<AugmentationPurchaseResult>.Rejected(
                    "augmentation-insufficient-funds",
                    $"{definition.Name} costs ${price:N0}.");
            default:
                return CommandResult<AugmentationPurchaseResult>.Rejected(
                    "augmentation-no-seller",
                    $"None of your factions sells {definition.Name}.");
        }

        context.Player.Money -= price;
        context.Augmentations.Queue(definition.Id);
        context.Emit(new AugmentationPurchased(definition.Id, sellerId, price));
        return CommandResult<AugmentationPurchaseResult>.Success(
            new AugmentationPurchaseResult(definition.Id, sellerId, price));
    }

    public static CommandResult<AugmentationInstallResult> Handle(
        InstallAugmentationsCommand command,
        Actor actor,
        IGameContext context)
    {
        if (context.Augmentations.Queued.IsDefaultOrEmpty)
        {
            return CommandResult<AugmentationInstallResult>.Rejected(
                "no-queued-augmentations",
                "No augmentations are queued for installation.");
        }

        var reset = context.Prestige();
        foreach (var gameEvent in reset.Events)
            context.Emit(gameEvent);
        return CommandResult<AugmentationInstallResult>.Success(
            new AugmentationInstallResult(reset.Installed, reset.InstallCount));
    }

    public static AugmentationCatalogQueryResult Handle(GetAugmentationCatalogQuery query, IGameContext context)
    {
        var offers = context.Content.Augmentations
            .Select(definition =>
            {
                var ownedLevels = context.Augmentations.GetInstalledLevel(definition.Id) +
                                  context.Augmentations.GetQueuedCount(definition.Id);
                var sellerId = AugmentationFormulas.FindOfferSeller(definition, context.Factions) ?? string.Empty;
                var price = AugmentationFormulas.CalculatePrice(
                    definition,
                    context.Augmentations.Queued.Length,
                    ownedLevels,
                    context.Balance);
                var reputationRequired = AugmentationFormulas.CalculateReputationRequirement(definition, ownedLevels, context.Balance);
                var availability = AugmentationFormulas.GetAvailability(
                    definition,
                    sellerId,
                    sellerId.Length == 0 ? 0d : context.Factions.GetReputation(sellerId),
                    price,
                    reputationRequired,
                    context.Player.Money,
                    ownedLevels,
                    context.Factions,
                    context.Augmentations);
                return new AugmentationOfferQueryResult(
                    definition.Id,
                    definition.Name,
                    definition.Description,
                    sellerId,
                    price,
                    reputationRequired,
                    definition.Repeatable,
                    availability,
                    definition.Prerequisites.IsDefault ? [] : definition.Prerequisites,
                    AugmentationFormulas.GetEffects(definition),
                    context.Augmentations.GetInstalledLevel(definition.Id),
                    context.Augmentations.GetQueuedCount(definition.Id),
                    definition.Repeatable || definition.SellerFactionIds.IsDefault
                        ? []
                        : definition.SellerFactionIds);
            })
            .ToImmutableArray();

        var installed = context.Augmentations.Installed
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new InstalledAugmentationQueryResult(pair.Key, pair.Value))
            .ToImmutableArray();
        var favorBefore = context.Factions.FavorSnapshot;
        var favorAfter = FactionFormulas.ConvertReputationToFavor(
            favorBefore,
            context.Factions.ReputationSnapshot,
            context.Balance);
        var queued = context.Augmentations.Queued;
        var installProjection = AugmentationFormulas.ProjectInstall(context.Augmentations.Installed, queued);
        return new AugmentationCatalogQueryResult(
            offers,
            queued,
            installed,
            context.Augmentations.InstallCount)
        {
            FavorBeforeInstallation = favorBefore,
            FavorAfterInstallation = favorAfter,
            InstalledAfterInstallation = installProjection.Levels
        };
    }

    private static CommandResult<string> ResolveSeller(
        IGameContext context,
        AugmentationDefinition definition,
        string? requestedFactionId)
    {
        if (!string.IsNullOrWhiteSpace(requestedFactionId))
        {
            var requested = context.Content.FindFaction(requestedFactionId);
            if (requested is null || !context.Factions.IsJoined(requested.Id))
            {
                return CommandResult<string>.Rejected(
                    "augmentation-faction-membership",
                    $"You are not a member of {requestedFactionId.Trim()}.");
            }
            if (!AugmentationFormulas.IsSoldBy(definition, requested.Id))
            {
                return CommandResult<string>.Rejected(
                    "augmentation-not-sold-by-faction",
                    $"{requested.Name} does not sell {definition.Name}.");
            }
            return CommandResult<string>.Success(requested.Id);
        }

        var sellerId = context.Factions.Joined
            .Where(factionId => AugmentationFormulas.IsSoldBy(definition, factionId))
            .OrderByDescending(context.Factions.GetReputation)
            .ThenBy(factionId => factionId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        return sellerId is null
            ? CommandResult<string>.Rejected("augmentation-no-seller", $"None of your factions sells {definition.Name}.")
            : CommandResult<string>.Success(sellerId);
    }
}
