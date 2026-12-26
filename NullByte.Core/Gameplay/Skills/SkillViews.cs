using NullByte.Core.Content;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Skills;

internal static class SkillViews
{
    public static ImmutableArray<SkillView> Create(
        GameContent content,
        BalanceConfig balance,
        IPlayerStateView player,
        AugmentationModifiers modifiers)
    {
        var builder = ImmutableArray.CreateBuilder<SkillView>(SkillIds.All.Count);
        foreach (var skillId in SkillIds.All)
        {
            var experience = player.GetExperience(skillId);
            var level = SkillFormulas.CalculateLevel(skillId, experience, balance, modifiers);
            var levelStart = SkillFormulas.CalculateExperienceForLevel(skillId, level, balance, modifiers);
            var nextLevel = SkillFormulas.CalculateExperienceForLevel(skillId, level + 1, balance, modifiers);
            builder.Add(new SkillView(skillId, level, experience, levelStart, nextLevel));
        }

        return builder.MoveToImmutable();
    }

    public static ImmutableArray<SkillQueryResult> CreateQueryResults(
        GameContent content,
        BalanceConfig balance,
        IPlayerStateView player,
        AugmentationModifiers modifiers)
    {
        var builder = ImmutableArray.CreateBuilder<SkillQueryResult>(SkillIds.All.Count);
        foreach (var skillId in SkillIds.All)
        {
            var experience = player.GetExperience(skillId);
            var level = SkillFormulas.CalculateLevel(skillId, experience, balance, modifiers);
            var levelStart = SkillFormulas.CalculateExperienceForLevel(skillId, level, balance, modifiers);
            var nextLevel = SkillFormulas.CalculateExperienceForLevel(skillId, level + 1, balance, modifiers);
            builder.Add(new SkillQueryResult(skillId, level, experience, levelStart, nextLevel));
        }

        return builder.MoveToImmutable();
    }
}
