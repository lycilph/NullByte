using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
using System.Globalization;

namespace NullByte.Presentation.Activities;

internal static class ActivityDisplay
{
    public static string Heading(ActivityKind kind) =>
        kind == ActivityKind.FactionWork ? "FOCUSED · FACTION WORK" : "FOCUSED · STUDY";

    public static string ModeLabel(ActivityMode mode) =>
        mode == ActivityMode.Focused ? "Focused" : "Background";

    public static string StudyLabel(string courseName, string facilityName) =>
        courseName.Length > 0 && facilityName.Length > 0
            ? $"{courseName} at {facilityName}"
            : courseName;

    public static string FactionWorkLabel(string factionName) =>
        $"Hacking work for {factionName}";

    public static string Details(ActivityView activity) =>
        activity.Kind == ActivityKind.FactionWork
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{Elapsed(activity.Elapsed)} elapsed · {activity.FactionReputationGained:0.##} reputation · {activity.HackingExperienceGained:0.##} Hacking XP")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{Elapsed(activity.Elapsed)} elapsed · ${activity.MoneySpent:N2} tuition · {activity.HackingExperienceGained:0.##} Hacking XP");

    public static string TerminalDetails(ActivityView activity) =>
        activity.Kind == ActivityKind.FactionWork
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"Elapsed: {Elapsed(activity.Elapsed)} | Reputation: {activity.FactionReputationGained:0.##} | Hacking XP: {activity.HackingExperienceGained:0.##}")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"Elapsed: {Elapsed(activity.Elapsed)} | Tuition: ${activity.MoneySpent:N2} | Hacking XP: {activity.HackingExperienceGained:0.##}");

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
        var catalog = await game.QueryAsync(new GetStudyCatalogQuery(), cancellationToken).ConfigureAwait(false);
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
}
