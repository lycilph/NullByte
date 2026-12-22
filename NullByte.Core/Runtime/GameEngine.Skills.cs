using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private void AwardSkillExperience(ImmutableDictionary<string, double> gains)
    {
        if (gains.IsEmpty)
            return;

        var modifiers = state.GetAugmentationModifiers();
        var before = SkillIds.All.ToDictionary(
            skillId => skillId,
            skillId => state.GetSkillLevel(skillId, modifiers),
            StringComparer.Ordinal);
        foreach (var (skillId, amount) in gains)
        {
            if (amount > 0d)
                state.Player.AddExperience(skillId, amount);
        }
        foreach (var skillId in SkillIds.All)
        {
            var after = state.GetSkillLevel(skillId, modifiers);
            if (after > before[skillId])
                Emit(new SkillLevelGained(skillId, before[skillId], after));
        }
    }
}
