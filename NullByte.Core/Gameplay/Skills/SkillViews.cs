using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Skills;

internal static class SkillViews
{
    public static ImmutableArray<SkillView> Create(
        BalanceConfig balance,
        IPlayerStateView player,
        AugmentationModifiers modifiers) =>
        SkillIds.All
            .Select(skillId =>
            {
                var experience = player.GetExperience(skillId);
                var level = SkillFormulas.CalculateLevel(skillId, experience, balance, modifiers);
                var levelStart = SkillFormulas.CalculateExperienceForLevel(skillId, level, balance, modifiers);
                var nextLevel = SkillFormulas.CalculateExperienceForLevel(skillId, level + 1, balance, modifiers);
                return new SkillView(skillId, level, experience, levelStart, nextLevel);
            })
            .ToImmutableArray();

    public static ImmutableArray<SkillQueryResult> CreateQueryResults(
        BalanceConfig balance,
        IPlayerStateView player,
        AugmentationModifiers modifiers) =>
        Create(balance, player, modifiers)
            .Select(skill => new SkillQueryResult(
                skill.Id,
                skill.Level,
                skill.Experience,
                skill.LevelStartExperience,
                skill.ExperienceForNextLevel))
            .ToImmutableArray();
}
