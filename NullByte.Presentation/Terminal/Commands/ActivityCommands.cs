using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Activities;
using System.Collections.Immutable;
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
            "company",
            "  company [apply|work] [company]  List companies or work for one",
            static () => true,
            CompanyAsync,
            [
                new TerminalArgumentCompletion(components.CompanySubcommands),
                new TerminalArgumentCompletion(components.CompanyIds)
            ]),
        new(
            "crime",
            "  crime [crime]        List crimes or start one",
            static () => true,
            CrimeAsync,
            [new TerminalArgumentCompletion(components.CrimeIds)]),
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

        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var course = FindCourse(catalog, arguments[1]);
        if (course is null)
            return [TerminalFormat.Error($"Unknown course: '{arguments[1]}'.")];

        FacilityView? facility = null;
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

    public async Task<IReadOnlyList<TerminalEntry>> CompanyAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListCompaniesAsync(cancellationToken).ConfigureAwait(false);
        if (arguments.Count != 3)
            return [TerminalFormat.Error("Usage: company [apply|work] <company>")];

        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var company = FindCompany(catalog, arguments[2]);
        if (company is null)
            return [TerminalFormat.Error($"Unknown company: '{arguments[2]}'.")];

        if (string.Equals(arguments[1], "apply", StringComparison.OrdinalIgnoreCase))
        {
            var result = await game.SendAsync(
                new ApplyForCompanyCommand(company.Id),
                Actor.Terminal,
                cancellationToken).ConfigureAwait(false);
            if (!result.IsSuccess)
                return [TerminalFormat.Error(result.Message ?? "Unable to apply for the company.")];
            var value = result.Value!;
            var rank = company.Ranks.FirstOrDefault(item =>
                string.Equals(item.Id, value.RankId, StringComparison.OrdinalIgnoreCase));
            return [new($"Applied to {company.Name}. Position: {rank?.Name ?? value.RankId}.", TerminalEntryKind.Output)];
        }
        if (string.Equals(arguments[1], "work", StringComparison.OrdinalIgnoreCase))
        {
            var result = await game.SendAsync(
                new StartCompanyWorkCommand(company.Id, ActivityMode.Focused),
                Actor.Terminal,
                cancellationToken).ConfigureAwait(false);
            if (!result.IsSuccess)
                return [TerminalFormat.Error(result.Message ?? "Unable to start company work.")];
            var value = result.Value!;
            var rank = company.Ranks.FirstOrDefault(item =>
                string.Equals(item.Id, value.RankId, StringComparison.OrdinalIgnoreCase));
            return [new($"Started working at {company.Name} as {rank?.Name ?? value.RankId}.", TerminalEntryKind.Output)];
        }

        return [TerminalFormat.Error("Usage: company [apply|work] <company>")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> CrimeAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListCrimesAsync(cancellationToken).ConfigureAwait(false);
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: crime [crime]")];

        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var crime = FindCrime(catalog, arguments[1]);
        if (crime is null)
            return [TerminalFormat.Error($"Unknown crime: '{arguments[1]}'.")];

        var result = await game.SendAsync(
            new StartCrimeCommand(crime.Id, ActivityMode.Focused),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        return result.IsSuccess
            ? [new($"Started crime {crime.Name}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to start the crime.")];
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

        var mode = ActivityDisplay.ModeLabel(activity.Mode);
        switch (activity.Target)
        {
            case ActivityTarget.FactionWork faction:
                {
                    var factionName = await ActivityDisplay
                        .ResolveFactionNameAsync(game, faction.FactionId, cancellationToken)
                        .ConfigureAwait(false);
                    var work = faction.WorkKind.ToString().ToLowerInvariant();
                    return
                    [
                        new($"Active faction work: {work} for {factionName}", TerminalEntryKind.Output),
                    new($"Mode: {mode}", TerminalEntryKind.Output),
                    new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
                    ];
                }
            case ActivityTarget.CompanyWork company:
                {
                    var names = await ActivityDisplay
                        .ResolveCompanyNamesAsync(game, company.CompanyId, company.RankId, cancellationToken)
                        .ConfigureAwait(false);
                    return
                    [
                        new($"Active company work: {ActivityDisplay.CompanyWorkLabel(names.RankName, names.CompanyName)}", TerminalEntryKind.Output),
                    new($"Mode: {mode}", TerminalEntryKind.Output),
                    new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
                    ];
                }
            case ActivityTarget.Crime crime:
                {
                    var crimeName = await ActivityDisplay
                        .ResolveCrimeNameAsync(game, crime.CrimeId, cancellationToken)
                        .ConfigureAwait(false);
                    return
                    [
                        new($"Active crime: {crimeName}", TerminalEntryKind.Output),
                    new($"Mode: {mode}", TerminalEntryKind.Output),
                    new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
                    ];
                }
            case ActivityTarget.Study study:
                {
                    var names = await ActivityDisplay
                        .ResolveStudyNamesAsync(game, study.CourseId, study.FacilityId, cancellationToken)
                        .ConfigureAwait(false);
                    return
                    [
                        new($"Active study: {ActivityDisplay.StudyLabel(names.CourseName, names.FacilityName)}", TerminalEntryKind.Output),
                    new($"Mode: {mode}", TerminalEntryKind.Output),
                    new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
                    ];
                }
            default:
                throw new InvalidOperationException("Unknown activity target.");
        }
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
        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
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
                        $"  {facilityName} ({offer.FacilityId}): {cost}, {ActivityDisplay.FormatRates(offer.ExperiencePerSecond)}"),
                    TerminalEntryKind.Output));
            }
        }

        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListCompaniesAsync(CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        if (catalog.Companies.IsDefaultOrEmpty)
            return [new("No companies are available.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry> { new("Companies:", TerminalEntryKind.System) };
        foreach (var company in catalog.Companies)
        {
            var status = company.IsEmployed ? $" (employed as {company.CurrentRankId})" : string.Empty;
            lines.Add(new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{company.Name} ({company.Id}){status} · reputation {company.Reputation:0.##}"),
                TerminalEntryKind.Output));
            foreach (var rank in company.Ranks)
            {
                var current = rank.IsCurrent ? " [current]" : string.Empty;
                lines.Add(new(
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"  {rank.Name} ({rank.Id}): ${rank.SalaryPerSecond:N2}/s, {rank.ReputationPerSecond:0.##} reputation/s, {ActivityDisplay.FormatRates(rank.ExperiencePerSecond)}{current}"),
                    TerminalEntryKind.Output));
                lines.Add(new($"    Requires: {rank.RequirementsText}", TerminalEntryKind.Output));
            }
        }

        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListCrimesAsync(CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        if (catalog.Crimes.IsDefaultOrEmpty)
            return [new("No crimes are available.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry> { new("Crimes:", TerminalEntryKind.System) };
        foreach (var crime in catalog.Crimes)
        {
            lines.Add(new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{crime.Name} ({crime.Id}): {crime.Duration.TotalSeconds:0.##}s, {crime.SuccessChance * 100d:0.#}% success, ${crime.MoneyReward:N2}"),
                TerminalEntryKind.Output));
            lines.Add(new(
                $"  Success: {FormatExperienceValues(crime.SuccessExperience)}",
                TerminalEntryKind.Output));
            lines.Add(new(
                $"  Failure: {FormatExperienceValues(crime.FailureExperience)}",
                TerminalEntryKind.Output));
        }

        return lines;
    }

    private static string FormatExperienceValues(ImmutableDictionary<string, double> experience)
    {
        var ordered = SkillIds.All
            .Concat(experience.Keys.Where(skillId => !SkillIds.All.Contains(skillId)))
            .Distinct(StringComparer.Ordinal)
            .Where(experience.ContainsKey)
            .Select(skillId => string.Create(
                CultureInfo.InvariantCulture,
                $"{experience[skillId]:0.##} {SkillIds.GetDisplayName(skillId)} XP"));
        return string.Join(", ", ordered);
    }

    private static CourseView? FindCourse(ActivityCatalogView catalog, string input) =>
        catalog.Courses.FirstOrDefault(course =>
            string.Equals(course.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(course.Name, input, StringComparison.OrdinalIgnoreCase));

    private static FacilityView? FindFacility(ActivityCatalogView catalog, string input) =>
        catalog.Facilities.FirstOrDefault(facility =>
            string.Equals(facility.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(facility.Name, input, StringComparison.OrdinalIgnoreCase));

    private static CompanyView? FindCompany(ActivityCatalogView catalog, string input) =>
        catalog.Companies.FirstOrDefault(company =>
            string.Equals(company.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(company.Name, input, StringComparison.OrdinalIgnoreCase));

    private static CrimeView? FindCrime(ActivityCatalogView catalog, string input) =>
        catalog.Crimes.FirstOrDefault(crime =>
            string.Equals(crime.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(crime.Name, input, StringComparison.OrdinalIgnoreCase));
}
