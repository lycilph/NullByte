using NullByte.Core.Content;
using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Activities;

internal static class ActivityProjection
{
    public static ActivityView? Create(ActivityState state, GameContent content) =>
        state.Target is not { } target
            ? null
            : new ActivityView(
                target,
                ResolveLabel(target, content),
                state.Mode,
                state.Elapsed,
                state.MoneySpent,
                state.MoneyEarned,
                state.FactionReputationGained,
                state.CompanyReputationGained,
                state.ExperienceGained,
                state.Attempts,
                state.Successes);

    private static ActivityLabelView ResolveLabel(ActivityTarget target, GameContent content) => target switch
    {
        ActivityTarget.Study study => ResolveCourse(study.CourseId, study.FacilityId, content),
        ActivityTarget.Training training => ResolveCourse(training.CourseId, training.FacilityId, content),
        ActivityTarget.FactionWork work => new ActivityLabelView(
            Require(content.FindFaction(work.FactionId), "faction", work.FactionId).Name,
            work.WorkKind.ToString()),
        ActivityTarget.CompanyWork work => ResolveCompanyWork(work, content),
        ActivityTarget.Crime crime => new ActivityLabelView(
            Require(content.FindCrime(crime.CrimeId), "crime", crime.CrimeId).Name,
            string.Empty),
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    private static ActivityLabelView ResolveCourse(string courseId, string facilityId, GameContent content) =>
        new(
            Require(content.FindCourse(courseId), "course", courseId).Name,
            Require(content.FindFacility(facilityId), "facility", facilityId).Name);

    private static ActivityLabelView ResolveCompanyWork(ActivityTarget.CompanyWork work, GameContent content)
    {
        var company = Require(content.FindCompany(work.CompanyId), "company", work.CompanyId);
        var career = Require(company.FindCareer(work.CareerId), "company career", work.CareerId);
        var rank = Require(career.FindRank(work.RankId), "company rank", work.RankId);
        return new ActivityLabelView(company.Name, $"{career.Name}, {rank.Name}");
    }

    private static T Require<T>(T? value, string kind, string id) where T : class =>
        value ?? throw new InvalidOperationException($"The active activity references missing {kind} '{id}'.");
}
