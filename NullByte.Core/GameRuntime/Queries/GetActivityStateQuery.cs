using NullByte.Core.Gameplay.Activities;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetActivityStateQuery : IGameQuery<ActivityStateView>;

public sealed record ActivityStateView(
    string Kind,
    string DefinitionId,
    string Mode,
    TimeSpan Elapsed,
    double Progress,
    double MoneyEarned,
    double ExperienceEarned,
    int Attempts,
    int Successes,
    bool Repeat,
    string? FacilityId,
    string? CareerId,
    int RankIndex,
    string DisplayName,
    string Lifecycle = "Active",
    ImmutableArray<string> AffectedSkills = default);

internal sealed class GetActivityStateQueryHandler(ActivityCatalog catalog)
    : IGameQueryHandler<GetActivityStateQuery, ActivityStateView>
{
    public ActivityStateView Handle(GetActivityStateQuery query, NullByte.Domain.GameState state)
    {
        var activity = state.Activities.Current ?? state.Activities.LastActivity;
        if (activity is null)
        {
            return new ActivityStateView(
                "Idle", "", "Background", TimeSpan.Zero, 0, 0, 0, 0, 0,
                false, null, null, 0, "", "Stopped");
        }

        var progress = activity.DurationSeconds > 0
            ? Math.Clamp(activity.CycleSeconds / activity.DurationSeconds, 0, 1)
            : 0;
        return new ActivityStateView(
            activity.Kind.ToString(),
            activity.DefinitionId,
            activity.Mode.ToString(),
            activity.Elapsed,
            progress,
            activity.MoneyEarned,
            activity.ExperienceEarned,
            activity.Attempts,
            activity.Successes,
            activity.Repeat,
            activity.FacilityId,
            activity.CareerId,
            activity.RankIndex,
            Describe(activity),
            activity.Lifecycle.ToString(),
            AffectedSkills(activity));
    }

    /// <summary>The skills the activity currently awards experience to, in skill order.</summary>
    private ImmutableArray<string> AffectedSkills(Activity activity)
    {
        IEnumerable<SkillKind> skills = activity.Kind switch
        {
            ActivityKind.Study or ActivityKind.Training =>
                Rewarded(catalog.Courses.FirstOrDefault(course => course.Id == activity.DefinitionId)?.ExperiencePerSecond),
            ActivityKind.Work => Rewarded(FindRank(activity)?.ExperiencePerSecond),
            ActivityKind.Crime =>
                Rewarded(catalog.Crimes.FirstOrDefault(crime => crime.Id == activity.DefinitionId)?.Experience),
            ActivityKind.FactionWork when activity.FactionWorkKind is { } workKind =>
                ActivityFormulas.FactionWorkSkills(workKind),
            _ => []
        };
        return [.. skills.Distinct().Order().Select(skill => skill.ToString())];
    }

    private static IEnumerable<SkillKind> Rewarded(IReadOnlyDictionary<SkillKind, double>? experience) =>
        experience?.Where(item => item.Value > 0).Select(item => item.Key) ?? [];

    private JobRank? FindRank(Activity activity)
    {
        var companyId = activity.CompanyId ?? activity.DefinitionId;
        var career = catalog.Companies
            .FirstOrDefault(company => company.Id.Equals(companyId, StringComparison.OrdinalIgnoreCase))
            ?.Careers.FirstOrDefault(candidate => candidate.Id.Equals(activity.CareerId, StringComparison.OrdinalIgnoreCase));
        return career is not null && activity.RankIndex >= 0 && activity.RankIndex < career.Ranks.Length
            ? career.Ranks[activity.RankIndex]
            : null;
    }

    private string Describe(Activity activity)
    {
        if (activity.Kind == ActivityKind.Work) return DescribeWork(activity);
        var name = ActivityNames.Format(activity.DefinitionId);
        return activity.FacilityId is null ? name : $"{name} at {ActivityNames.Format(activity.FacilityId)}";
    }

    private string DescribeWork(Activity activity)
    {
        var companyId = activity.CompanyId ?? activity.DefinitionId;
        var company = ActivityNames.Format(companyId);
        var career = catalog.Companies
            .FirstOrDefault(definition => definition.Id.Equals(companyId, StringComparison.OrdinalIgnoreCase))
            ?.Careers.FirstOrDefault(definition => definition.Id.Equals(activity.CareerId, StringComparison.OrdinalIgnoreCase));
        return career is not null && activity.RankIndex >= 0 && activity.RankIndex < career.Ranks.Length
            ? $"{company}, {career.Ranks[activity.RankIndex].Title}"
            : company;
    }
}
