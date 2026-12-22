using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Operations;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<AugmentationPurchaseResult> Handle(PurchaseAugmentationCommand command, Actor actor)
    {
        if (string.IsNullOrWhiteSpace(command.AugmentationId))
            return CommandResult<AugmentationPurchaseResult>.Rejected("augmentation-not-found", "That augmentation does not exist.");

        var definition = state.Content.FindAugmentation(command.AugmentationId);
        if (definition is null)
            return CommandResult<AugmentationPurchaseResult>.Rejected("augmentation-not-found", "That augmentation does not exist.");

        var seller = ResolveSeller(definition, command.FactionId);
        if (!seller.IsSuccess)
            return CommandResult<AugmentationPurchaseResult>.Rejected(seller.RejectionCode!, seller.Message!);

        var sellerId = seller.Value!;
        var ownedLevels = state.Augmentations.GetInstalledLevel(definition.Id) + state.Augmentations.GetQueuedCount(definition.Id);
        var price = AugmentationFormulas.CalculatePrice(
            definition,
            state.Augmentations.Queued.Length,
            ownedLevels,
            state.Balance);
        var reputationRequired = AugmentationFormulas.CalculateReputationRequirement(definition, ownedLevels, state.Balance);
        var sellerReputation = state.Factions.GetReputation(sellerId);
        var availability = AugmentationFormulas.GetAvailability(
            definition,
            sellerId,
            sellerReputation,
            price,
            reputationRequired,
            state.Player.Money,
            ownedLevels,
            state.Factions,
            state.Augmentations);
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
                    !state.Augmentations.IsInstalled(id) && state.Augmentations.GetQueuedCount(id) == 0);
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

        state.Player.Money -= price;
        state.Augmentations.Queue(definition.Id);
        Emit(new AugmentationPurchased(definition.Id, sellerId, price));
        return CommandResult<AugmentationPurchaseResult>.Success(
            new AugmentationPurchaseResult(definition.Id, sellerId, price));
    }

    private CommandResult<string> ResolveSeller(Content.AugmentationDefinition definition, string? requestedFactionId)
    {
        if (!string.IsNullOrWhiteSpace(requestedFactionId))
        {
            var requested = state.Content.FindFaction(requestedFactionId);
            if (requested is null || !state.Factions.IsJoined(requested.Id))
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

        var sellerId = state.Factions.Joined
            .Where(factionId => AugmentationFormulas.IsSoldBy(definition, factionId))
            .OrderByDescending(state.Factions.GetReputation)
            .ThenBy(factionId => factionId, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        return sellerId is null
            ? CommandResult<string>.Rejected("augmentation-no-seller", $"None of your factions sells {definition.Name}.")
            : CommandResult<string>.Success(sellerId);
    }

    private CommandResult<AugmentationInstallResult> Handle(InstallAugmentationsCommand command, Actor actor)
    {
        var queued = state.Augmentations.Queued;
        if (queued.IsDefaultOrEmpty)
        {
            return CommandResult<AugmentationInstallResult>.Rejected(
                "no-queued-augmentations",
                "No augmentations are queued for installation.");
        }

        var newInstalledLevels = state.Augmentations.Installed.ToDictionary(
            pair => pair.Key,
            pair => pair.Value,
            StringComparer.OrdinalIgnoreCase);
        var installedEvents = new List<(string AugmentationId, int Level)>(queued.Length);
        foreach (var augmentationId in queued)
        {
            var level = newInstalledLevels.GetValueOrDefault(augmentationId) + 1;
            newInstalledLevels[augmentationId] = level;
            installedEvents.Add((augmentationId, level));
        }

        var installCount = checked(state.Augmentations.InstallCount + 1);
        var newFavor = FactionFormulas.ConvertReputationToFavor(
            state.Factions.FavorSnapshot,
            state.Factions.ReputationSnapshot,
            state.Balance);
        var homeServer = state.Player.HomeServer;
        var (homeFiles, homeDirectories) = state.Files.CaptureHost(homeServer);
        var activeOperations = state.Operations.Active
            .Select(operation => (operation.Id, operation.Type, operation.TargetHostname, operation.Owner))
            .ToArray();
        var nextState = new GameState(setup);
        nextState.Augmentations.RestoreInstalled(
            newInstalledLevels.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            installCount);
        nextState.Factions.RestoreFavor(newFavor);
        nextState.Hardware.CarryPermanentFrom(state.Hardware);
        nextState.Progression.CarryPermanentFrom(state.Progression);
        nextState.Files.ReplaceHost(homeServer, homeDirectories, homeFiles);
        nextState.Speed = state.Speed;
        nextState.IsPaused = state.IsPaused;
        var newInvitations = FactionRules.InviteEligible(nextState);

        state = nextState;
        foreach (var (id, type, targetHostname, owner) in activeOperations)
            Emit(new OperationCanceled(id, OperationName(type), targetHostname, owner));
        foreach (var (augmentationId, level) in installedEvents)
            Emit(new AugmentationInstalled(augmentationId, level));
        Emit(new PrestigeCompleted(installCount));
        foreach (var factionId in newInvitations)
            Emit(new FactionInvited(factionId));
        return CommandResult<AugmentationInstallResult>.Success(
            new AugmentationInstallResult([.. queued], installCount));
    }

    private AugmentationCatalogView Handle(GetAugmentationCatalogQuery query)
    {
        var offers = state.Content.Augmentations
            .Select(definition =>
            {
                var ownedLevels = state.Augmentations.GetInstalledLevel(definition.Id) +
                                  state.Augmentations.GetQueuedCount(definition.Id);
                var sellerId = AugmentationFormulas.FindOfferSeller(definition, state.Factions) ?? string.Empty;
                var price = AugmentationFormulas.CalculatePrice(
                    definition,
                    state.Augmentations.Queued.Length,
                    ownedLevels,
                    state.Balance);
                var reputationRequired = AugmentationFormulas.CalculateReputationRequirement(definition, ownedLevels, state.Balance);
                var availability = AugmentationFormulas.GetAvailability(
                    definition,
                    sellerId,
                    sellerId.Length == 0 ? 0d : state.Factions.GetReputation(sellerId),
                    price,
                    reputationRequired,
                    state.Player.Money,
                    ownedLevels,
                    state.Factions,
                    state.Augmentations);
                return new AugmentationOfferView(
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
                    state.Augmentations.GetInstalledLevel(definition.Id),
                    state.Augmentations.GetQueuedCount(definition.Id));
            })
            .ToImmutableArray();

        var installed = state.Augmentations.Installed
            .OrderBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .Select(pair => new InstalledAugmentationView(pair.Key, pair.Value))
            .ToImmutableArray();
        var favorBefore = state.Factions.FavorSnapshot;
        var favorAfter = FactionFormulas.ConvertReputationToFavor(
            favorBefore,
            state.Factions.ReputationSnapshot,
            state.Balance);
        return new AugmentationCatalogView(
            offers,
            state.Augmentations.Queued,
            installed,
            state.Augmentations.InstallCount)
        {
            FavorBeforeInstallation = favorBefore,
            FavorAfterInstallation = favorAfter
        };
    }
}
