using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<HardwarePurchaseResult> Handle(PurchaseHardwareCommand command, Actor actor)
    {
        if (string.IsNullOrWhiteSpace(command.HardwareId))
        {
            return CommandResult<HardwarePurchaseResult>.Rejected(
                "hardware-not-found",
                "That hardware does not exist.");
        }

        var definition = state.Content.FindHardware(command.HardwareId);
        if (definition is null)
        {
            return CommandResult<HardwarePurchaseResult>.Rejected(
                "hardware-not-found",
                "That hardware does not exist.");
        }

        if (!state.Chronicle.IsUnlocked(UnlockIds.HardwareCommand))
        {
            return CommandResult<HardwarePurchaseResult>.Rejected(
                "unlock-required",
                "Hardware purchasing is locked until you find a hardware advert.");
        }

        var availability = HardwareRules.GetAvailability(definition, state.Hardware, state.Player.Money);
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
                    .Where(prerequisite => !state.Hardware.IsOwned(prerequisite))
                    .Select(prerequisite => state.Content.FindHardware(prerequisite)?.Name ?? prerequisite);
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

        state.Player.Money -= definition.Price;
        state.Hardware.Add(definition.OwnershipScope, definition.Id);
        Emit(new HardwarePurchased(definition.Id, definition.Price, definition.OwnershipScope));

        var lifetime = definition.OwnershipScope == HardwareOwnershipScope.Permanent
            ? Lifetime.Permanent
            : Lifetime.Run;
        foreach (var effect in definition.Effects)
        {
            switch (effect)
            {
                case GrantGameplayUnlockEffect grant:
                    var wasUnlocked = state.Chronicle.IsUnlocked(grant.UnlockId);
                    state.Chronicle.Grant(lifetime, grant.UnlockId);
                    if (!wasUnlocked)
                        Emit(new UnlockGranted(grant.UnlockId, lifetime));
                    break;
                case UnlockPresentationEffect:
                    break;
            }
        }

        return CommandResult<HardwarePurchaseResult>.Success(
            new HardwarePurchaseResult(definition.Id, definition.Price, definition.OwnershipScope));
    }

    private HardwareCatalogView Handle(GetHardwareCatalogQuery query)
    {
        var offers = state.Content.Hardware
            .Select(definition => new HardwareOfferView(
                definition.Id,
                definition.Name,
                definition.Description,
                definition.Price,
                definition.OwnershipScope,
                definition.Prerequisites.IsDefault ? [] : definition.Prerequisites,
                definition.Effects,
                state.Hardware.IsOwned(definition.Id),
                HardwareRules.GetAvailability(definition, state.Hardware, state.Player.Money)))
            .ToImmutableArray();
        return new HardwareCatalogView(offers);
    }
}
