using NullByte.Core.Content;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

internal static class FactionRules
{
    public static ImmutableArray<string> GetEligibleInvitations(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        var builder = ImmutableArray.CreateBuilder<string>();
        foreach (var faction in state.Content.Factions.OrderBy(faction => faction.Id, StringComparer.OrdinalIgnoreCase))
        {
            if (state.Factions.IsInvited(faction.Id) || state.Factions.IsJoined(faction.Id))
                continue;
            if (IsBlockedByEnemy(state, faction))
                continue;
            if (!MeetsRequirements(state, faction))
                continue;
            builder.Add(faction.Id);
        }

        return builder.ToImmutable();
    }

    public static ImmutableArray<string> InviteEligible(GameState state)
    {
        var eligible = GetEligibleInvitations(state);
        foreach (var factionId in eligible)
            state.Factions.Invite(factionId);
        return eligible;
    }

    public static bool IsBlockedByEnemy(GameState state, FactionDefinition faction)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(faction);
        if (faction.Enemies.IsDefaultOrEmpty)
            return false;

        return faction.Enemies.Any(enemyId => state.Factions.IsJoined(enemyId));
    }

    private static bool MeetsRequirements(GameState state, FactionDefinition faction)
    {
        var requirements = faction.Requirements;
        if (state.GetHackingLevel() < requirements.HackingLevel)
            return false;
        if (state.Player.Money < requirements.Money)
            return false;
        return state.Augmentations.InstalledCount >= requirements.InstalledAugmentations;
    }
}
