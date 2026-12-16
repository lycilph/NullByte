using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetSkillProgressQuery : IGameQuery<SkillProgressView>;

public sealed record SkillProgressView(ImmutableArray<SkillThresholdView> Skills);

/// <summary>The experience at which a skill reached its current level and at which it reaches the next one.</summary>
public sealed record SkillThresholdView(string Skill, int Level, double ExperienceAtLevel, double ExperienceForNextLevel);

internal sealed class GetSkillProgressQueryHandler(SkillFormulas skills)
    : IGameQueryHandler<GetSkillProgressQuery, SkillProgressView>
{
    public SkillProgressView Handle(GetSkillProgressQuery query, NullByte.Domain.GameState state) => new(
        Enum.GetValues<SkillKind>()
            .Select(kind =>
            {
                var level = skills.CalculateLevel(kind, state.Player.Skills.GetExperience(kind));
                return new SkillThresholdView(
                    kind.ToString(),
                    level,
                    skills.CalculateExperienceForLevel(kind, level),
                    skills.CalculateExperienceForLevel(kind, level + 1));
            })
            .ToImmutableArray());
}
