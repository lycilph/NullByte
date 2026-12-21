using NullByte.Core.Content;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Hardware;

internal static class HardwareRules
{
    public static ImmutableArray<string> GetPresentationUnlocks(GameContent content, HardwareState hardware) =>
        content.Hardware
            .Where(definition => hardware.IsOwned(definition.Id))
            .SelectMany(definition => definition.Effects.OfType<UnlockPresentationEffect>())
            .Select(effect => effect.FeatureId)
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();

    public static HardwareAvailability GetAvailability(
        HardwareDefinition definition,
        HardwareState hardware,
        decimal money)
    {
        if (hardware.IsOwned(definition.Id))
            return HardwareAvailability.AlreadyOwned;
        if (!definition.Prerequisites.IsDefaultOrEmpty &&
            definition.Prerequisites.Any(prerequisite => !hardware.IsOwned(prerequisite)))
            return HardwareAvailability.MissingPrerequisites;
        return money < definition.Price
            ? HardwareAvailability.InsufficientFunds
            : HardwareAvailability.Available;
    }
}
