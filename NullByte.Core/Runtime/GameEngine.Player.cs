using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<SetHackingLevelResult> Handle(SetHackingLevelCommand command, Actor actor)
    {
        if (command.Level < 1)
            return CommandResult<SetHackingLevelResult>.Rejected("invalid-hacking-level", "Hacking level must be at least 1.");

        var modifiers = state.GetAugmentationModifiers();
        double threshold;
        try
        {
            threshold = SkillFormulas.CalculateExperienceForLevel(SkillIds.Hacking, command.Level, state.Balance, modifiers);
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or InvalidOperationException)
        {
            return CommandResult<SetHackingLevelResult>.Rejected("hacking-level-too-high", "That hacking level is too high.");
        }

        var experience = threshold + 1d;
        if (!double.IsFinite(experience))
            return CommandResult<SetHackingLevelResult>.Rejected("hacking-level-too-high", "That hacking level is too high.");

        var levelBefore = state.GetHackingLevel();
        state.Player.SetExperience(SkillIds.Hacking, experience);
        var levelAfter = state.GetHackingLevel();
        if (levelAfter > levelBefore)
            Emit(new SkillLevelGained(SkillIds.Hacking, levelBefore, levelAfter));

        return CommandResult<SetHackingLevelResult>.Success(
            new SetHackingLevelResult(levelAfter, experience));
    }

    private PlayerProfileView Handle(GetPlayerProfileQuery _) =>
        new(
            state.Player.Money,
            state.Player.HomeServer,
            state.Player.CurrentServer,
            state.Player.CurrentDirectory,
            state.GetHackingLevel(),
            state.Player.HackingExperience,
            state.Player.DiscoveredServers.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
            CreateSkillViews(state, state.GetAugmentationModifiers()));
}
