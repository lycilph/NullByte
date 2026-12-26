using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Player;

internal static class PlayerHandlers
{
    public static CommandResult<SetHackingLevelResult> Handle(
        SetHackingLevelCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (command.Level < 1)
            return CommandResult<SetHackingLevelResult>.Rejected("invalid-hacking-level", "Hacking level must be at least 1.");

        var modifiers = context.GetAugmentationModifiers();
        double threshold;
        try
        {
            threshold = SkillFormulas.CalculateExperienceForLevel(SkillIds.Hacking, command.Level, context.Balance, modifiers);
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or InvalidOperationException)
        {
            return CommandResult<SetHackingLevelResult>.Rejected("hacking-level-too-high", "That hacking level is too high.");
        }

        var experience = threshold + 1d;
        if (!double.IsFinite(experience))
            return CommandResult<SetHackingLevelResult>.Rejected("hacking-level-too-high", "That hacking level is too high.");

        var levelBefore = context.GetHackingLevel();
        context.Player.SetExperience(SkillIds.Hacking, experience);
        var levelAfter = context.GetHackingLevel();
        if (levelAfter > levelBefore)
            context.Emit(new SkillLevelGained(SkillIds.Hacking, levelBefore, levelAfter));

        return CommandResult<SetHackingLevelResult>.Success(
            new SetHackingLevelResult(levelAfter, experience));
    }

    public static PlayerProfileView Handle(GetPlayerProfileQuery query, IGameQueryContext context) =>
        new(
            context.Player.Money,
            context.Network.Get(context.Player.HomeServerId).Hostname,
            context.Network.Get(context.Player.CurrentServerId).Hostname,
            context.Player.CurrentDirectory,
            context.GetHackingLevel(),
            context.Player.HackingExperience,
            context.Player.DiscoveredServers
                .Select(serverId => context.Network.Get(serverId).Hostname)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToImmutableArray(),
            SkillViews.Create(context.Content, context.Balance, context.Player, context.GetAugmentationModifiers()));
}
