using NullByte.Core.Gameplay;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetActivityConfigurationQuery : IGameQuery<ActivityConfigurationView>;

public sealed record GetActivityStateQuery : IGameQuery<ActivityStateView>;

public sealed record GetSkillProgressQuery : IGameQuery<SkillProgressView>;

/// <summary>A skill name paired with an amount; the unit (per second or per attempt) is defined by the owning view.</summary>
public sealed record SkillValueView(string Skill, double Value);

/// <summary>
/// Everything the activity pages display. Rates are focused-mode rates with balance multipliers applied,
/// so they match what the simulation awards. Work ranks the player cannot work at yet are not included.
/// </summary>
public sealed record ActivityConfigurationView(
    ImmutableArray<WorkCompanyView> Work,
    CourseAreaView Study,
    CourseAreaView Training,
    ImmutableArray<CrimeOptionView> Crime);

public sealed record WorkCompanyView(string Id, string Name, double Reputation, ImmutableArray<WorkCareerView> Careers);

/// <summary>The rank the player would work at in a career: the current rank when employed, otherwise the best qualified rank.</summary>
public sealed record WorkCareerView(
    string Id,
    string Name,
    bool IsEmployed,
    string RankTitle,
    int RankIndex,
    double SalaryPerSecond,
    double ReputationPerSecond,
    ImmutableArray<SkillValueView> ExperiencePerSecond,
    double? NextRankReputation,
    int RankCount = 0);

public sealed record CourseAreaView(ImmutableArray<FacilityView> Facilities, ImmutableArray<CourseView> Courses);

public sealed record FacilityView(string Id, string Name, double ExperienceMultiplier, decimal CostMultiplier);

public sealed record CourseView(string Id, string Name, ImmutableArray<string> AllowedFacilityIds, ImmutableArray<CourseOfferView> Offers);

/// <summary>What a course costs and awards per second at one facility.</summary>
public sealed record CourseOfferView(
    string FacilityId,
    decimal CostPerSecond,
    ImmutableArray<SkillValueView> ExperiencePerSecond);

public sealed record CrimeOptionView(
    string Id,
    string Name,
    double DurationSeconds,
    double MoneyOnSuccess,
    double SuccessChance,
    ImmutableArray<SkillValueView> ExperienceOnSuccess);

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

public sealed record SkillProgressView(ImmutableArray<SkillThresholdView> Skills);

/// <summary>The experience at which a skill reached its current level and at which it reaches the next one.</summary>
public sealed record SkillThresholdView(string Skill, int Level, double ExperienceAtLevel, double ExperienceForNextLevel);

internal sealed class GetActivityConfigurationQueryHandler(ActivityCatalog catalog, ActivityFormulas formulas, SkillFormulas skills)
    : IGameQueryHandler<GetActivityConfigurationQuery, ActivityConfigurationView>
{
    public ActivityConfigurationView Handle(GetActivityConfigurationQuery query, NullByte.Domain.GameState state) => new(
        GetWork(state),
        GetCourses(ActivityKind.Study),
        GetCourses(ActivityKind.Training),
        GetCrime(state));

    private ImmutableArray<WorkCompanyView> GetWork(NullByte.Domain.GameState state) => catalog.Companies
        .Select(company =>
        {
            var held = state.Employment.GetJob(company.Id);
            var reputation = state.Employment.GetReputation(company.Id);
            var careers = company.Careers
                .Where(career => !career.Ranks.IsEmpty)
                .Select(career => CreateCareer(career, held, state, reputation))
                .OfType<WorkCareerView>()
                .ToImmutableArray();
            return new WorkCompanyView(company.Id, ActivityNames.Format(company.Id), reputation, careers);
        })
        .Where(company => !company.Careers.IsEmpty)
        .ToImmutableArray();

    private WorkCareerView? CreateCareer(
        CareerDefinition career,
        (string Career, int Rank)? held,
        NullByte.Domain.GameState state,
        double reputation)
    {
        var rankIndex = WorkRanks.Resolve(career, held, state, reputation, skills);
        if (rankIndex < 0) return null;

        rankIndex = Math.Min(rankIndex, career.Ranks.Length - 1);
        var rank = career.Ranks[rankIndex];
        var isEmployed = held is { } job && job.Career.Equals(career.Id, StringComparison.OrdinalIgnoreCase);
        double? nextRankReputation = rankIndex + 1 < career.Ranks.Length
            ? career.Ranks[rankIndex + 1].RequiredReputation
            : null;
        return new WorkCareerView(
            career.Id,
            ActivityNames.Format(career.Id),
            isEmployed,
            rank.Title,
            rankIndex,
            formulas.JobSalary(rank.SalaryPerSecond, ActivityMode.Focused),
            formulas.JobReputationPerSecond(rank, state.Player.Skills) * formulas.RewardFactor(ActivityMode.Focused),
            ToValues(rank.ExperiencePerSecond, rate => formulas.JobExperience(rate, ActivityMode.Focused)),
            nextRankReputation,
            career.Ranks.Length);
    }

    private CourseAreaView GetCourses(ActivityKind kind)
    {
        var facilities = catalog.Facilities.Where(facility => facility.Kind == kind).ToImmutableArray();
        var courses = catalog.Courses
            .Where(course => course.Kind == kind)
            .Select(course => new CourseView(
                course.Id,
                ActivityNames.Format(course.Id),
                course.AllowedFacilityIds,
                facilities.Where(facility => course.AllowedFacilityIds.IsDefaultOrEmpty || course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase))
                    .Select(facility => CreateOffer(course, facility)).ToImmutableArray()))
            .ToImmutableArray();
        return new CourseAreaView(
            facilities
                .Select(facility => new FacilityView(
                    facility.Id,
                    ActivityNames.Format(facility.Id),
                    facility.ExperienceMultiplier,
                    facility.CostMultiplier))
                .ToImmutableArray(),
            courses);
    }

    // Mirrors the simulation: free courses do not receive the facility experience multiplier.
    private CourseOfferView CreateOffer(CourseDefinition course, FacilityDefinition facility)
    {
        var facilityFactor = course.CostPerSecond > 0 ? facility.ExperienceMultiplier : 1;
        return new CourseOfferView(
            facility.Id,
            formulas.ClassCost(course.CostPerSecond, facility.CostMultiplier, TimeSpan.FromSeconds(1)),
            ToValues(course.ExperiencePerSecond, rate => formulas.ClassExperience(rate * facilityFactor, ActivityMode.Focused)));
    }

    private ImmutableArray<CrimeOptionView> GetCrime(NullByte.Domain.GameState state) => catalog.Crimes
        .Select(crime => new CrimeOptionView(
            crime.Id,
            ActivityNames.Format(crime.Id),
            crime.DurationSeconds,
            formulas.CrimeMoney(crime.Reward, ActivityMode.Focused),
            formulas.CrimeChance(crime, state.Player.Skills),
            ToValues(crime.Experience, rate => rate * formulas.CrimeExperienceFactor(true, ActivityMode.Focused))))
        .ToImmutableArray();

    private static ImmutableArray<SkillValueView> ToValues(
        IReadOnlyDictionary<SkillKind, double> values,
        Func<double, double> convert) => values
        .OrderBy(item => item.Key)
        .Select(item => new SkillValueView(item.Key.ToString(), convert(item.Value)))
        .ToImmutableArray();
}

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
