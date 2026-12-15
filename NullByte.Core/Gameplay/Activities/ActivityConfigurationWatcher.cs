using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;

namespace NullByte.Core.Gameplay.Activities;

/// <summary>
/// Detects changes in the inputs of the activity configuration queries by comparing a compact stamp of
/// skill levels, employment and resolved work ranks between publications. It allocates nothing per call.
/// </summary>
internal sealed class ActivityConfigurationWatcher(ActivityCatalog catalog, SkillFormulas skills)
{
    private static readonly SkillKind[] kinds = Enum.GetValues<SkillKind>();
    private readonly int stampLength = kinds.Length + catalog.Companies.Sum(company => company.Careers.Length * 2);
    private int[]? current;
    private int[]? previous;

    /// <summary>
    /// Records the state's stamp and returns true when it differs from the previous call.
    /// The first call only establishes the baseline and returns false.
    /// </summary>
    public bool Observe(GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var stamp = current ??= new int[stampLength];
        var index = 0;
        foreach (var kind in kinds)
            stamp[index++] = skills.CalculateLevel(kind, state.Player.Skills.GetExperience(kind));

        foreach (var company in catalog.Companies)
        {
            var held = state.Employment.GetJob(company.Id);
            var reputation = state.Employment.GetReputation(company.Id);
            foreach (var career in company.Careers)
            {
                stamp[index++] = career.Ranks.IsEmpty ? -1 : WorkRanks.Resolve(career, held, state, reputation, skills);
                stamp[index++] = held is { } job && job.Career.Equals(career.Id, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            }
        }

        var changed = previous is not null && !previous.AsSpan().SequenceEqual(stamp);
        (current, previous) = (previous ?? new int[stampLength], stamp);
        return changed;
    }
}
