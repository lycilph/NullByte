using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class ActivityCommands
{
    private readonly IGame game;

    public ActivityCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "study",
            "  study [course] [facility]  List study courses or start one",
            static () => true,
            StudyAsync,
            [
                new TerminalArgumentCompletion(components.StudyCourses),
                new TerminalArgumentCompletion(components.StudyFacilities)
            ]),
        new(
            "focus",
            "  focus                Return the active activity to focused mode",
            static () => true,
            FocusAsync),
        new(
            "activity",
            "  activity             Show the active activity",
            static () => true,
            ActivityAsync),
        new(
            "stop",
            "  stop                 Stop the active activity",
            static () => true,
            StopAsync)
    ];

    public async Task<IReadOnlyList<TerminalEntry>> StudyAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListStudyAsync(cancellationToken).ConfigureAwait(false);
        if (arguments.Count > 3)
            return [TerminalFormat.Error("Usage: study [course] [facility]")];

        var catalog = await game.QueryAsync(new GetStudyCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var course = FindCourse(catalog, arguments[1]);
        if (course is null)
            return [TerminalFormat.Error($"Unknown course: '{arguments[1]}'.")];

        StudyFacilityView? facility = null;
        if (arguments.Count == 3)
        {
            facility = FindFacility(catalog, arguments[2]);
            if (facility is null)
                return [TerminalFormat.Error($"Unknown facility: '{arguments[2]}'.")];
            if (!course.Offers.Any(offer => string.Equals(
                    offer.FacilityId,
                    facility.Id,
                    StringComparison.OrdinalIgnoreCase)))
            {
                return [TerminalFormat.Error($"'{course.Id}' is not offered at '{facility.Id}'.")];
            }
        }

        var result = await game.SendAsync(
            new StartStudyCommand(course.Id, facility?.Id, ActivityMode.Focused),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "The course could not be started.")];

        var facilityName = FindFacility(catalog, result.Value!.FacilityId)?.Name ?? result.Value.FacilityId;
        return [new($"Started studying {course.Name} at {facilityName}.", TerminalEntryKind.Output)];
    }

    public async Task<IReadOnlyList<TerminalEntry>> FocusAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: focus")];

        var result = await game.SendAsync(
            new SetActivityModeCommand(ActivityMode.Focused),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? [new("Activity switched to focused mode.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to switch to focused mode.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> ActivityAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: activity")];

        var activity = game.Current.Activity;
        if (activity is null)
            return [new("No active activity.", TerminalEntryKind.System)];

        var mode = activity.Mode == ActivityMode.Focused ? "Focused" : "Background";
        if (activity.Kind == ActivityKind.FactionWork)
        {
            var factions = await game.QueryAsync(new GetFactionsQuery(), cancellationToken).ConfigureAwait(false);
            var factionName = factions.Factions.FirstOrDefault(faction =>
                    string.Equals(faction.Id, activity.FactionId, StringComparison.OrdinalIgnoreCase))?.Name
                ?? activity.FactionId;
            var work = activity.WorkKind.ToString().ToLowerInvariant();
            return
            [
                new($"Active faction work: {work} for {factionName}", TerminalEntryKind.Output),
                new($"Mode: {mode}", TerminalEntryKind.Output),
                new(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Elapsed: {FormatElapsed(activity.Elapsed)} | Reputation: {activity.FactionReputationGained:0.##} | Hacking XP: {activity.HackingExperienceGained:0.##}"),
                    TerminalEntryKind.Output)
            ];
        }

        var catalog = await game.QueryAsync(new GetStudyCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var courseName = catalog.Courses.FirstOrDefault(course =>
                string.Equals(course.Id, activity.CourseId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? activity.CourseId;
        var facilityName = catalog.Facilities.FirstOrDefault(facility =>
                string.Equals(facility.Id, activity.FacilityId, StringComparison.OrdinalIgnoreCase))?.Name
            ?? activity.FacilityId;
        return
        [
            new($"Active study: {courseName} at {facilityName}", TerminalEntryKind.Output),
            new($"Mode: {mode}", TerminalEntryKind.Output),
            new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"Elapsed: {FormatElapsed(activity.Elapsed)} | Tuition: ${activity.MoneySpent:N2} | Hacking XP: {activity.HackingExperienceGained:0.##}"),
                TerminalEntryKind.Output)
        ];
    }

    public async Task<IReadOnlyList<TerminalEntry>> StopAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: stop")];

        var result = await game.SendAsync(
            new StopActivityCommand(),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? [new("Activity stopped.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to stop the activity.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListStudyAsync(CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetStudyCatalogQuery(), cancellationToken).ConfigureAwait(false);
        if (catalog.Courses.IsDefaultOrEmpty)
            return [new("No study courses are available.", TerminalEntryKind.System)];

        var facilityNames = catalog.Facilities
            .Where(facility => facility is not null)
            .ToDictionary(facility => facility.Id, facility => facility.Name, StringComparer.OrdinalIgnoreCase);
        var lines = new List<TerminalEntry> { new("Study courses:", TerminalEntryKind.System) };
        foreach (var course in catalog.Courses)
        {
            lines.Add(new($"{course.Name} ({course.Id})", TerminalEntryKind.Output));
            foreach (var offer in course.Offers)
            {
                var facilityName = facilityNames.GetValueOrDefault(offer.FacilityId, offer.FacilityId);
                var cost = offer.CostPerSecond == 0m
                    ? "free"
                    : string.Create(CultureInfo.InvariantCulture, $"${offer.CostPerSecond:N2}/s");
                lines.Add(new(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"  {facilityName} ({offer.FacilityId}): {cost}, {offer.HackingExperiencePerSecond:0.##} Hacking XP/s"),
                    TerminalEntryKind.Output));
            }
        }

        return lines;
    }

    private static StudyCourseView? FindCourse(StudyCatalogView catalog, string input) =>
        catalog.Courses.FirstOrDefault(course =>
            string.Equals(course.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(course.Name, input, StringComparison.OrdinalIgnoreCase));

    private static StudyFacilityView? FindFacility(StudyCatalogView catalog, string input) =>
        catalog.Facilities.FirstOrDefault(facility =>
            string.Equals(facility.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(facility.Name, input, StringComparison.OrdinalIgnoreCase));

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
