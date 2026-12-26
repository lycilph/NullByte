using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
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
            "  study [course] [facility]  List university courses or start one",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ActivitiesLearn),
            StudyAsync,
            [
                new TerminalArgumentCompletion(components.StudyCourses),
                new TerminalArgumentCompletion(components.StudyFacilities)
            ]),
        new(
            "train",
            "  train [course] [facility]  List gym courses or start one",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ActivitiesLearn),
            TrainAsync,
            [
                new TerminalArgumentCompletion(components.TrainingCourses),
                new TerminalArgumentCompletion(components.TrainingFacilities)
            ]),
        new(
            "company",
            "  company [apply|work] [company] [career]  List companies or work for one",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ActivitiesWork),
            CompanyAsync,
            [
                new TerminalArgumentCompletion(components.CompanySubcommands),
                new TerminalArgumentCompletion(components.CompanyIds),
                new TerminalArgumentCompletion(components.CompanyCareers)
            ]),
        new(
            "crime",
            "  crime [crime]        List crimes or start one",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ActivitiesCrime),
            CrimeAsync,
            [new TerminalArgumentCompletion(components.CrimeIds)]),
        new(
            "focus",
            "  focus                Return the active activity to focused mode",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ActivitiesManage),
            FocusAsync),
        new(
            "activity",
            "  activity             Show the active activity",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ActivitiesManage),
            ActivityAsync),
        new(
            "stop",
            "  stop                 Stop the active activity",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ActivitiesManage),
            StopAsync)
    ];

    public Task<IReadOnlyList<TerminalEntry>> StudyAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken) =>
        StartCourseAsync(
            arguments,
            FacilityKind.University,
            "study",
            "studying",
            cancellationToken);

    public Task<IReadOnlyList<TerminalEntry>> TrainAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken) =>
        StartCourseAsync(
            arguments,
            FacilityKind.Gym,
            "train",
            "training in",
            cancellationToken);

    public async Task<IReadOnlyList<TerminalEntry>> CompanyAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListCompaniesAsync(cancellationToken).ConfigureAwait(false);
        if (arguments.Count is < 3 or > 4)
            return [TerminalFormat.Error("Usage: company [apply|work] <company> [career]")];

        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var company = FindCompany(catalog, arguments[2]);
        if (company is null)
            return [TerminalFormat.Error($"Unknown company: '{arguments[2]}'.")];

        string? careerId = null;
        if (arguments.Count == 4)
        {
            var career = FindCareer(company, arguments[3]);
            if (career is null)
                return [TerminalFormat.Error($"Unknown career: '{arguments[3]}'.")];
            careerId = career.Id;
        }

        if (string.Equals(arguments[1], "apply", StringComparison.OrdinalIgnoreCase))
        {
            var result = await game.SendAsync(
                new ApplyForCompanyCommand(company.Id, careerId),
                Actor.Terminal,
                cancellationToken).ConfigureAwait(false);
            if (!result.IsSuccess)
                return [TerminalFormat.Error(result.Message ?? "Unable to apply for the company.")];
            var value = result.Value!;
            var career = company.Careers.FirstOrDefault(item =>
                string.Equals(item.Id, value.CareerId, StringComparison.OrdinalIgnoreCase));
            var rank = career?.Ranks.FirstOrDefault(item =>
                string.Equals(item.Id, value.RankId, StringComparison.OrdinalIgnoreCase));
            return [new($"Applied to {company.Name}. Career: {career?.Name ?? value.CareerId}, position: {rank?.Name ?? value.RankId}.", TerminalEntryKind.Output)];
        }
        if (string.Equals(arguments[1], "work", StringComparison.OrdinalIgnoreCase))
        {
            var result = await game.SendAsync(
                new StartCompanyWorkCommand(company.Id, careerId, ActivityMode.Focused),
                Actor.Terminal,
                cancellationToken).ConfigureAwait(false);
            if (!result.IsSuccess)
                return [TerminalFormat.Error(result.Message ?? "Unable to start company work.")];
            var value = result.Value!;
            var career = company.Careers.FirstOrDefault(item =>
                string.Equals(item.Id, value.CareerId, StringComparison.OrdinalIgnoreCase));
            var rank = career?.Ranks.FirstOrDefault(item =>
                string.Equals(item.Id, value.RankId, StringComparison.OrdinalIgnoreCase));
            return [new($"Started working at {company.Name} as {career?.Name ?? value.CareerId}, {rank?.Name ?? value.RankId}.", TerminalEntryKind.Output)];
        }

        return [TerminalFormat.Error("Usage: company [apply|work] <company> [career]")];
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

    public Task<IReadOnlyList<TerminalEntry>> ActivityAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error("Usage: activity")]);

        var activity = game.Current.Activity;
        if (activity is null)
        {
            return Task.FromResult<IReadOnlyList<TerminalEntry>>(
                [new("No active activity.", TerminalEntryKind.System)]);
        }

        var mode = ActivityDisplay.ModeLabel(activity.Mode);
        IReadOnlyList<TerminalEntry> entries = activity.Target switch
        {
            ActivityTarget.FactionWork faction =>
            [
                new(
                    $"Active faction work: {faction.WorkKind.ToString().ToLowerInvariant()} for {activity.Label.Name}",
                    TerminalEntryKind.Output),
                new($"Mode: {mode}", TerminalEntryKind.Output),
                new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
            ],
            ActivityTarget.CompanyWork =>
            [
                new($"Active company work: {ActivityDisplay.Label(activity)}", TerminalEntryKind.Output),
                new($"Mode: {mode}", TerminalEntryKind.Output),
                new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
            ],
            ActivityTarget.Crime =>
            [
                new($"Active crime: {ActivityDisplay.Label(activity)}", TerminalEntryKind.Output),
                new($"Mode: {mode}", TerminalEntryKind.Output),
                new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
            ],
            ActivityTarget.Study =>
            [
                new($"Active study: {ActivityDisplay.Label(activity)}", TerminalEntryKind.Output),
                new($"Mode: {mode}", TerminalEntryKind.Output),
                new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
            ],
            ActivityTarget.Training =>
            [
                new($"Active training: {ActivityDisplay.Label(activity)}", TerminalEntryKind.Output),
                new($"Mode: {mode}", TerminalEntryKind.Output),
                new(ActivityDisplay.TerminalDetails(activity), TerminalEntryKind.Output)
            ],
            _ => throw new InvalidOperationException("Unknown activity target.")
        };
        return Task.FromResult(entries);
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

    private async Task<IReadOnlyList<TerminalEntry>> StartCourseAsync(
        IReadOnlyList<string> arguments,
        FacilityKind kind,
        string commandName,
        string startedVerb,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
            return await ListCoursesAsync(kind, commandName, cancellationToken).ConfigureAwait(false);
        if (arguments.Count > 3)
            return [TerminalFormat.Error($"Usage: {commandName} [course] [facility]")];

        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var course = catalog.Courses.FirstOrDefault(candidate =>
            candidate.Kind == kind &&
            (string.Equals(candidate.Id, arguments[1], StringComparison.OrdinalIgnoreCase) ||
             string.Equals(candidate.Name, arguments[1], StringComparison.OrdinalIgnoreCase)));
        if (course is null)
            return [TerminalFormat.Error($"Unknown course: '{arguments[1]}'.")];

        FacilityQueryResult? facility = null;
        if (arguments.Count == 3)
        {
            facility = FindFacility(catalog, arguments[2]);
            if (facility is null || facility.Kind != kind)
                return [TerminalFormat.Error($"Unknown facility: '{arguments[2]}'.")];
            if (!course.Offers.Any(offer => string.Equals(
                    offer.FacilityId,
                    facility.Id,
                    StringComparison.OrdinalIgnoreCase)))
            {
                return [TerminalFormat.Error($"'{course.Id}' is not offered at '{facility.Id}'.")];
            }
        }

        CommandResult<TerminalEntry> result;
        if (kind == FacilityKind.Gym)
        {
            var training = await game.SendAsync(
                new StartTrainingCommand(course.Id, facility?.Id, ActivityMode.Focused),
                Actor.Terminal,
                cancellationToken).ConfigureAwait(false);
            result = training.IsSuccess
                ? CommandResult<TerminalEntry>.Success(new TerminalEntry(string.Empty))
                : CommandResult<TerminalEntry>.Rejected(training.RejectionCode!, training.Message!);
        }
        else
        {
            var study = await game.SendAsync(
                new StartStudyCommand(course.Id, facility?.Id, ActivityMode.Focused),
                Actor.Terminal,
                cancellationToken).ConfigureAwait(false);
            result = study.IsSuccess
                ? CommandResult<TerminalEntry>.Success(new TerminalEntry(string.Empty))
                : CommandResult<TerminalEntry>.Rejected(study.RejectionCode!, study.Message!);
        }

        if (!result.IsSuccess)
            return [TerminalFormat.Error(result.Message ?? "The course could not be started.")];

        var defaultFacilityId = course.Offers.FirstOrDefault()?.FacilityId;
        var facilityName = facility is not null
            ? facility.Name
            : defaultFacilityId is not null
                ? FindFacility(catalog, defaultFacilityId)?.Name ?? defaultFacilityId
                : string.Empty;
        return [new($"Started {startedVerb} {course.Name} at {facilityName}.", TerminalEntryKind.Output)];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListCoursesAsync(
        FacilityKind kind,
        string commandName,
        CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetActivityCatalogQuery(), cancellationToken).ConfigureAwait(false);
        var courses = catalog.Courses.Where(course => course.Kind == kind).ToArray();
        if (courses.Length == 0)
            return [new($"No {commandName} courses are available.", TerminalEntryKind.System)];

        var facilityNames = catalog.Facilities
            .Where(facility => facility is not null)
            .ToDictionary(facility => facility.Id, facility => facility.Name, StringComparer.OrdinalIgnoreCase);
        var lines = new List<TerminalEntry>
        {
            new(kind == FacilityKind.Gym ? "Training courses:" : "Study courses:", TerminalEntryKind.System)
        };
        foreach (var course in courses)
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
            var status = company.IsEmployed
                ? $" (employed as {company.CurrentCareerId}/{company.CurrentRankId})"
                : string.Empty;
            lines.Add(new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{company.Name} ({company.Id}){status} · reputation {company.Reputation:0.##}"),
                TerminalEntryKind.Output));
            foreach (var career in company.Careers)
            {
                lines.Add(new($"  Career: {career.Name} ({career.Id})", TerminalEntryKind.Output));
                foreach (var rank in career.Ranks)
                {
                    var current = rank.IsCurrent ? " [current]" : string.Empty;
                    lines.Add(new(
                        string.Create(
                            CultureInfo.InvariantCulture,
                            $"    {rank.Name} ({rank.Id}): ${rank.SalaryPerSecond:N2}/s, {rank.ReputationPerSecond:0.##} reputation/s, {ActivityDisplay.FormatRates(rank.ExperiencePerSecond)}{current}"),
                        TerminalEntryKind.Output));
                    lines.Add(new($"      Requires: {rank.RequirementsText}", TerminalEntryKind.Output));
                }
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

    private static FacilityQueryResult? FindFacility(ActivityCatalogQueryResult catalog, string input) =>
        catalog.Facilities.FirstOrDefault(facility =>
            string.Equals(facility.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(facility.Name, input, StringComparison.OrdinalIgnoreCase));

    private static CompanyQueryResult? FindCompany(ActivityCatalogQueryResult catalog, string input) =>
        catalog.Companies.FirstOrDefault(company =>
            string.Equals(company.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(company.Name, input, StringComparison.OrdinalIgnoreCase));

    private static CompanyCareerQueryResult? FindCareer(CompanyQueryResult company, string input) =>
        company.Careers.FirstOrDefault(career =>
            string.Equals(career.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(career.Name, input, StringComparison.OrdinalIgnoreCase));

    private static CrimeQueryResult? FindCrime(ActivityCatalogQueryResult catalog, string input) =>
        catalog.Crimes.FirstOrDefault(crime =>
            string.Equals(crime.Id, input, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(crime.Name, input, StringComparison.OrdinalIgnoreCase));
}
