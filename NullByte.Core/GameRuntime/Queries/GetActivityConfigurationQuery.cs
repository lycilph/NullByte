using NullByte.Core.Gameplay.Activities;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetActivityConfigurationQuery : IGameQuery<ActivityConfigurationView>;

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
        Career career,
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
    private CourseOfferView CreateOffer(Course course, Facility facility)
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
