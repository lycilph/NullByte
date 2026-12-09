using System.Collections.Immutable;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetActivityConfigurationQuery : IGameQuery<ActivityConfigurationView>;

public sealed record GetActivityStateQuery : IGameQuery<ActivityStateView>;

public sealed record ActivityOptionView(
    string Id,
    string Kind,
    string Description,
    double CostPerSecond,
    double RewardPerSecond,
    string? FacilityId = null,
    string? CareerId = null,
    double? SuccessChance = null);

public sealed record ActivityConfigurationView(
    ImmutableArray<ActivityOptionView> Study,
    ImmutableArray<ActivityOptionView> Training,
    ImmutableArray<ActivityOptionView> Work,
    ImmutableArray<ActivityOptionView> Crime);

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
    string Lifecycle = "Active");

internal sealed class GetActivityConfigurationQueryHandler(ActivityCatalog catalog, ActivityFormulas formulas)
    : IGameQueryHandler<GetActivityConfigurationQuery, ActivityConfigurationView>
{
    public ActivityConfigurationView Handle(GetActivityConfigurationQuery query, NullByte.Domain.GameState state) => new(
        GetCourses(ActivityKind.Study),
        GetCourses(ActivityKind.Training),
        GetWorkOptions(state),
        GetCrimeOptions(state));

    private ImmutableArray<ActivityOptionView> GetCourses(ActivityKind kind)
    {
        var courses = catalog.Courses
            .Where(course => course.Kind == kind)
            .Select(course => new ActivityOptionView(
                course.Id,
                kind.ToString(),
                $"{FormatCost(course.CostPerSecond)}; {FormatExperience(course.ExperiencePerSecond)}",
                (double)course.CostPerSecond,
                course.ExperiencePerSecond.Values.Sum()));

        var facilities = catalog.Facilities
            .Where(facility => facility.Kind == kind)
            .Select(facility => new ActivityOptionView(
                facility.Id,
                "Facility",
                $"Experience ×{facility.ExperienceMultiplier:N1}; cost ×{facility.CostMultiplier:N1}",
                0,
                0));

        return courses.Concat(facilities).ToImmutableArray();
    }

    private ImmutableArray<ActivityOptionView> GetWorkOptions(NullByte.Domain.GameState state) => catalog.Companies
        .SelectMany(company => company.Careers.SelectMany(career => career.Ranks.Select((rank, index) =>
            new ActivityOptionView(
                company.Id,
                $"Work — {rank.Title}",
                $"{career.Id}; rank {index + 1}; ${rank.SalaryPerSecond:N2}/s; " +
                $"company reputation {state.Employment.GetReputation(company.Id):N0}/{rank.RequiredReputation:N0}; " +
                $"requirements: {FormatRequirements(rank.RequiredLevels)}",
                0,
                rank.SalaryPerSecond,
                company.Id,
                career.Id))))
        .ToImmutableArray();

    private ImmutableArray<ActivityOptionView> GetCrimeOptions(NullByte.Domain.GameState state) => catalog.Crimes
        .Select(crime =>
        {
            var chance = formulas.CrimeChance(crime, state.Player.Skills);
            return new ActivityOptionView(
                crime.Id,
                "Crime",
                $"{crime.DurationSeconds:N0}s; reward ${crime.Reward:N0}; success chance {chance:P1}",
                0,
                (double)crime.Reward,
                SuccessChance: chance);
        })
        .ToImmutableArray();

    private static string FormatCost(decimal cost) => cost == 0 ? "Free" : $"${cost:N2}/s";

    private static string FormatExperience(IReadOnlyDictionary<NullByte.Domain.Players.SkillKind, double> experience) =>
        string.Join(", ", experience.Select(item => $"{item.Key} {item.Value:N2} XP/s"));

    private static string FormatRequirements(IReadOnlyDictionary<NullByte.Domain.Players.SkillKind, int> requirements) =>
        requirements.Count == 0
            ? "none"
            : string.Join(", ", requirements.Select(item => $"{item.Key} {item.Value}"));
}

internal sealed class GetActivityStateQueryHandler : IGameQueryHandler<GetActivityStateQuery, ActivityStateView>
{
    public ActivityStateView Handle(GetActivityStateQuery query, NullByte.Domain.GameState state)
    {
        var activity = state.Activities.Current ?? state.Activities.LastActivity;
        if (activity is null)
        {
            return new ActivityStateView(
                "Idle", "", "Background", TimeSpan.Zero, 0, 0, 0, 0, 0,
                false, null, null, 0, "Stopped");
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
            activity.Lifecycle.ToString());
    }
}
