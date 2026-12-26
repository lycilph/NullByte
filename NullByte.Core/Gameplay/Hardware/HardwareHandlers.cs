using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Gameplay.Hardware;

internal static class HardwareHandlers
{
    public static CommandResult<HardwarePurchaseResult> Handle(
        PurchaseHardwareCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.HardwareId))
        {
            return CommandResult<HardwarePurchaseResult>.Rejected(
                "hardware-not-found",
                "That hardware does not exist.");
        }

        var definition = context.Content.FindHardware(command.HardwareId);
        if (definition is null)
        {
            return CommandResult<HardwarePurchaseResult>.Rejected(
                "hardware-not-found",
                "That hardware does not exist.");
        }

        if (!context.Chronicle.IsUnlocked(UnlockIds.HardwareCommand))
        {
            return CommandResult<HardwarePurchaseResult>.Rejected(
                "unlock-required",
                "Hardware purchasing is locked until you find a hardware advert.");
        }

        var availability = context.Hardware.GetAvailability(definition, context.Player.Money);
        switch (availability)
        {
            case HardwareAvailability.Available:
                break;
            case HardwareAvailability.AlreadyOwned:
                return CommandResult<HardwarePurchaseResult>.Rejected(
                    "hardware-already-owned",
                    $"You already own {definition.Name}.");
            case HardwareAvailability.MissingPrerequisites:
                var missing = (definition.Prerequisites.IsDefaultOrEmpty ? [] : definition.Prerequisites)
                    .Where(prerequisite => !context.Hardware.IsOwned(prerequisite))
                    .Select(prerequisite => context.Content.FindHardware(prerequisite)?.Name ?? prerequisite);
                return CommandResult<HardwarePurchaseResult>.Rejected(
                    "hardware-prerequisites",
                    $"{definition.Name} requires {string.Join(", ", missing)} first.");
            case HardwareAvailability.InsufficientFunds:
                return CommandResult<HardwarePurchaseResult>.Rejected(
                    "hardware-insufficient-funds",
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{definition.Name} costs ${definition.Price:N0}."));
            default:
                return CommandResult<HardwarePurchaseResult>.Rejected(
                    "hardware-not-available",
                    $"{definition.Name} is not available.");
        }

        foreach (var effect in definition.Effects)
        {
            switch (effect)
            {
                case UnlockPresentationEffect presentation when !string.IsNullOrWhiteSpace(presentation.FeatureId):
                case GrantGameplayUnlockEffect grant when !string.IsNullOrWhiteSpace(grant.UnlockId):
                    break;
                default:
                    return CommandResult<HardwarePurchaseResult>.Rejected(
                        "invalid-hardware-effect",
                        $"{definition.Name} has an invalid effect.");
            }
        }

        context.Player.Money -= definition.Price;
        context.Hardware.Add(definition.OwnershipScope, definition.Id);
        context.Emit(new HardwarePurchased(definition.Id, definition.Price, definition.OwnershipScope));

        var lifetime = definition.OwnershipScope == HardwareOwnershipScope.Permanent
            ? Lifetime.Permanent
            : Lifetime.Run;
        foreach (var effect in definition.Effects)
        {
            switch (effect)
            {
                case GrantGameplayUnlockEffect grant:
                    var wasUnlocked = context.Chronicle.IsUnlocked(grant.UnlockId);
                    context.Chronicle.Grant(lifetime, grant.UnlockId);
                    if (!wasUnlocked)
                        context.Emit(new UnlockGranted(grant.UnlockId, lifetime));
                    break;
                case UnlockPresentationEffect:
                    break;
            }
        }

        return CommandResult<HardwarePurchaseResult>.Success(
            new HardwarePurchaseResult(definition.Id, definition.Price, definition.OwnershipScope));
    }

    public static HardwareCatalogQueryResult Handle(GetHardwareCatalogQuery query, IGameQueryContext context)
    {
        var offers = context.Content.Hardware
            .Select(definition => new HardwareOfferQueryResult(
                definition.Id,
                definition.Name,
                definition.Description,
                definition.Price,
                definition.OwnershipScope,
                definition.Prerequisites.IsDefault ? [] : definition.Prerequisites,
                definition.Effects,
                context.Hardware.IsOwned(definition.Id),
                context.Hardware.GetAvailability(definition, context.Player.Money)))
            .ToImmutableArray();
        return new HardwareCatalogQueryResult(offers);
    }
}
