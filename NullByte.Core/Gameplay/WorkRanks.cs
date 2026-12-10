using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

/// <summary>Resolves the rank a player works at; shared by the start command and the activity queries.</summary>
internal static class WorkRanks
{
    /// <summary>Returns the highest rank whose reputation and skill requirements are met in order, or -1.</summary>
    public static int FindHighestQualified(
        CareerDefinition career,
        NullByte.Domain.GameState state,
        double reputation,
        SkillFormulas skills)
    {
        var highest = -1;
        for (var index = 0; index < career.Ranks.Length; index++)
        {
            var rank = career.Ranks[index];
            if (rank.RequiredReputation > reputation || rank.RequiredLevels.Any(requirement =>
                    skills.CalculateLevel(requirement.Key, state.Player.Skills.GetExperience(requirement.Key)) < requirement.Value))
            {
                break;
            }

            highest = index;
        }

        return highest;
    }

    /// <summary>Returns the rank to work at: the highest qualified rank, or the held rank when it is higher.</summary>
    public static int Resolve(
        CareerDefinition career,
        (string Career, int Rank)? held,
        NullByte.Domain.GameState state,
        double reputation,
        SkillFormulas skills)
    {
        var highest = FindHighestQualified(career, state, reputation, skills);
        if (held is { } job && job.Career.Equals(career.Id, StringComparison.OrdinalIgnoreCase))
        {
            highest = Math.Max(highest, job.Rank);
        }

        return highest;
    }
}
