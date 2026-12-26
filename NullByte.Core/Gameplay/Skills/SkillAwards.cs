using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Skills;

internal static class SkillAwards
{
    public static void AwardExperience(IGameMutableContext context, ImmutableDictionary<string, double> gains)
    {
        if (gains.IsEmpty)
            return;

        var modifiers = context.GetAugmentationModifiers();
        var before = SkillIds.All.ToDictionary(
            skillId => skillId,
            skillId => context.GetSkillLevel(skillId, modifiers),
            StringComparer.Ordinal);
        foreach (var (skillId, amount) in gains)
        {
            if (amount > 0d)
                context.Player.AddExperience(skillId, amount);
        }
        foreach (var skillId in SkillIds.All)
        {
            var after = context.GetSkillLevel(skillId, modifiers);
            if (after > before[skillId])
                context.Emit(new SkillLevelGained(skillId, before[skillId], after));
        }
    }

    private static int GetSkillLevel(this IGameMutableContext context, string skillId, AugmentationModifiers modifiers) =>
        SkillFormulas.CalculateLevel(
            skillId,
            context.Player.GetExperience(skillId),
            context.Balance,
            modifiers);
}
