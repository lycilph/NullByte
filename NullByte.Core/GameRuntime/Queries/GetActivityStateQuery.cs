using NullByte.Core.Gameplay.Activities;
using NullByte.Domain.Activities;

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
    string Lifecycle = "Active");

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
            activity.Lifecycle.ToString());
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
