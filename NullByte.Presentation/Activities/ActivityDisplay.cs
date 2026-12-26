using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Presentation.Activities;

internal static class ActivityDisplay
{
    public static string Heading(ActivityTarget target) => target switch
    {
        ActivityTarget.FactionWork => "FOCUSED · FACTION WORK",
        ActivityTarget.CompanyWork => "FOCUSED · COMPANY WORK",
        ActivityTarget.Crime => "FOCUSED · CRIME",
        ActivityTarget.Study => "FOCUSED · STUDY",
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    public static string ModeLabel(ActivityMode mode) =>
        mode == ActivityMode.Focused ? "Focused" : "Background";

    public static string StudyLabel(string courseName, string facilityName) =>
        courseName.Length > 0 && facilityName.Length > 0
            ? $"{courseName} at {facilityName}"
            : courseName;

    public static string FactionWorkLabel(string factionName) =>
        $"Hacking work for {factionName}";

    public static string CompanyWorkLabel(string rankName, string companyName) =>
        rankName.Length > 0 && companyName.Length > 0
            ? $"{rankName} at {companyName}"
            : companyName.Length > 0 ? companyName : rankName;

    public static string CrimeLabel(string crimeName) => crimeName;

    public static string Details(ActivityView activity) => activity.Target switch
    {
        ActivityTarget.FactionWork => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · {activity.FactionReputationGained:0.##} reputation · {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.CompanyWork => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · ${activity.MoneyEarned:N2} earned · {activity.CompanyReputationGained:0.##} reputation · {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Crime => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · ${activity.MoneyEarned:N2} earned · {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Study => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · ${activity.MoneySpent:N2} tuition · {FormatExperience(activity.ExperienceGained)}"),
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    public static string TerminalDetails(ActivityView activity) => activity.Target switch
    {
        ActivityTarget.FactionWork => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Reputation: {activity.FactionReputationGained:0.##} | {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.CompanyWork => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Earned: ${activity.MoneyEarned:N2} | Company reputation: {activity.CompanyReputationGained:0.##} | {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Crime => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Earned: ${activity.MoneyEarned:N2} | {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Study => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Tuition: ${activity.MoneySpent:N2} | {FormatExperience(activity.ExperienceGained)}"),
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    public static string FormatExperience(ImmutableDictionary<string, double> experience)
    {
        if (experience is null || experience.Count == 0)
            return "0 XP";

        var ordered = SkillIds.All
            .Concat(experience.Keys.Where(skillId => !SkillIds.All.Contains(skillId)))
            .Distinct(StringComparer.Ordinal)
            .Where(experience.ContainsKey)
            .Select(skillId => string.Create(
                CultureInfo.InvariantCulture,
                $"{experience[skillId]:0.##} {SkillIds.GetDisplayName(skillId)} XP"));
        return string.Join(", ", ordered);
    }

    public static string FormatRates(ImmutableDictionary<string, double> rates)
    {
        if (rates is null || rates.Count == 0)
            return "0 XP/s";

        var ordered = SkillIds.All
            .Concat(rates.Keys.Where(skillId => !SkillIds.All.Contains(skillId)))
            .Distinct(StringComparer.Ordinal)
            .Where(rates.ContainsKey)
            .Select(skillId => string.Create(
                CultureInfo.InvariantCulture,
                $"{rates[skillId]:0.##} {SkillIds.GetDisplayName(skillId)} XP/s"));
        return string.Join(", ", ordered);
    }

    public static string Elapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);

    public static async Task<(string CourseName, string FacilityName)> ResolveStudyNamesAsync(
        IGame game,
        string courseId,
        string facilityId,
        CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var courseName = catalog.Courses.FirstOrDefault(course =>
                string.Equals(course.Id, courseId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? courseId;
        var facilityName = catalog.Facilities.FirstOrDefault(facility =>
                string.Equals(facility.Id, facilityId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? facilityId;
        return (courseName, facilityName);
    }

    public static async Task<string> ResolveFactionNameAsync(
        IGame game,
        string factionId,
        CancellationToken cancellationToken)
    {
        var factions = await game.QueryAsync(new GetFactionsQuery(), cancellationToken).ConfigureAwait(false);
        return factions.Factions.FirstOrDefault(faction =>
                string.Equals(faction.Id, factionId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? factionId;
    }

    public static async Task<(string CompanyName, string RankName)> ResolveCompanyNamesAsync(
        IGame game,
        string companyId,
        string rankId,
        CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var company = catalog.Companies.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, companyId, StringComparison.OrdinalIgnoreCase));
        var companyName = company?.Name ?? companyId;
        var rankName = company?.Ranks.FirstOrDefault(rank =>
                string.Equals(rank.Id, rankId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? rankId;
        return (companyName, rankName);
    }

    public static async Task<string> ResolveCrimeNameAsync(
        IGame game,
        string crimeId,
        CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        return catalog.Crimes.FirstOrDefault(crime =>
                string.Equals(crime.Id, crimeId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? crimeId;
    }
}
