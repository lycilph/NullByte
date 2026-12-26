using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;

namespace NullByte.Presentation.Terminal;

internal static class TerminalCapabilities
{
    public static bool IsUnlocked(IGame game, string unlockId) =>
        game.Current.Mode == ProgressionMode.Freeplay ||
        game.Current.Unlocks.Unlocked.Contains(unlockId, StringComparer.OrdinalIgnoreCase);

    public static bool IsUnlocked(IGame game, params string[] unlockIds) =>
        unlockIds.All(unlockId => IsUnlocked(game, unlockId));
}
