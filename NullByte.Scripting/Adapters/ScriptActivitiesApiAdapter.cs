using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptActivitiesApiAdapter(ScriptApiAdapter core) : IScriptActivitiesApi
{
    public async Task<ScriptActivityActionResult> WorkAsync(string company, string career = "")
    {
        if (string.IsNullOrWhiteSpace(company))
            return new ScriptActivityActionResult(false, "A company name is required.", "invalid-argument");

        var config = await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.work").ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Work, company, item => item.Id, item => item.Name);
        if (found is null)
            return new ScriptActivityActionResult(false, $"Unknown company: '{company}'.", "activity-definition-not-found");

        WorkCareerView? resolvedCareer = null;
        if (!string.IsNullOrWhiteSpace(career))
        {
            resolvedCareer = ScriptNameMatching.Find(found.Careers, career, item => item.Id, item => item.Name);
            if (resolvedCareer is null)
                return new ScriptActivityActionResult(false, $"Unknown career '{career}' at '{found.Id}'.", "activity-career-not-found");
        }

        return await StartAsync(new StartActivityCommand(
            ActivityArea.Work, found.Id,
            CareerId: resolvedCareer?.Id,
            Mode: ActivityAttentionMode.Background)).ConfigureAwait(false);
    }

    public async Task<ScriptActivityActionResult> StudyAsync(string course, string university = "") =>
        await StartCourseAsync(
            isTraining: false, course, university, "course", "university").ConfigureAwait(false);

    public async Task<ScriptActivityActionResult> TrainAsync(string skill, string gym = "") =>
        await StartCourseAsync(
            isTraining: true, skill, gym, "training course", "gym").ConfigureAwait(false);

    public async Task<ScriptCrimeOutcome> CrimeAsync(string crime)
    {
        if (string.IsNullOrWhiteSpace(crime))
        {
            return new ScriptCrimeOutcome(
                false, false, false, 0, 0, EmptyExperience(),
                "A crime name is required.", "invalid-argument");
        }

        var config = await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.crime").ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Crime, crime, item => item.Id, item => item.Name);
        if (found is null)
        {
            return new ScriptCrimeOutcome(
                false, false, false, 0, 0, EmptyExperience(),
                $"Unknown crime: '{crime}'.", "activity-definition-not-found");
        }

        var experienceBefore = core.Game.Current.SkillExperience;
        try
        {
            await core.SubmitAsync(new StartActivityCommand(
                ActivityArea.Crime, found.Id,
                Mode: ActivityAttentionMode.Background, Repeat: false),
                "The crime could not be started.").ConfigureAwait(false);
        }
        catch (ScriptApiException exception)
        {
            return new ScriptCrimeOutcome(
                false, false, false, found.SuccessChance, 0, EmptyExperience(), exception.Message, exception.Code);
        }

        // Poll the activity state until this attempt resolves (or is stopped).
        // Script-lifetime cancellation surfaces through the queries' token.
        ActivityStateView state;
        do
        {
            state = await core.QueryAsync(new GetActivityStateQuery(), "activities.crime").ConfigureAwait(false);
            if (state.Lifecycle == "Active")
                await Task.Delay(50, core.CancellationToken).ConfigureAwait(false);
        }
        while (state.Lifecycle == "Active" && string.Equals(state.DefinitionId, found.Id, StringComparison.OrdinalIgnoreCase));

        var completed = state.Lifecycle == "Completed";
        var succeeded = completed && state.Successes >= 1;
        var experience = core.Game.Current.SkillExperience;
        var gained = new Dictionary<string, double>();
        foreach (var (skill, value) in experience)
        {
            var delta = value - experienceBefore.GetValueOrDefault(skill);
            if (delta > 0)
                gained[skill.ToLowerInvariant()] = delta;
        }

        return new ScriptCrimeOutcome(
            true,
            completed,
            succeeded,
            found.SuccessChance,
            completed ? state.MoneyEarned : 0,
            gained,
            succeeded ? "The attempt succeeded." :
            completed ? "The attempt failed." :
            "The attempt was stopped before it finished.");
    }

    public async Task<bool> StopAsync()
    {
        try
        {
            await core.SubmitAsync(new StopActivityCommand(), "The activity could not be stopped.").ConfigureAwait(false);
            return true;
        }
        catch (ScriptApiException exception) when (exception.Code == "no-active-activity")
        {
            return false;
        }
    }

    public async Task<ScriptActivityStatus?> GetStatusAsync()
    {
        var state = await core.QueryAsync(new GetActivityStateQuery()).ConfigureAwait(false);
        if (state.Lifecycle != "Active")
            return null;

        var kind = state.Kind switch
        {
            "Study" => "study",
            "Training" => "train",
            "Work" => "work",
            "Crime" => "crime",
            _ => state.Kind.ToLowerInvariant(),
        };
        return new ScriptActivityStatus(
            kind,
            state.DisplayName,
            string.Equals(state.Mode, "Background", StringComparison.OrdinalIgnoreCase),
            state.Elapsed,
            state.MoneyEarned,
            state.ExperienceEarned,
            state.Attempts,
            state.Successes);
    }

    public async Task<int> GetSkillLevelAsync(string skill)
    {
        var canonical = ScriptNameMatching.NormalizeSkill(skill) ?? throw ScriptNameMatching.UnknownSkill(skill);
        var progress = await core.QueryAsync(new GetSkillProgressQuery()).ConfigureAwait(false);
        return progress.Skills.FirstOrDefault(item => string.Equals(item.Skill, canonical, StringComparison.OrdinalIgnoreCase))?.Level
            ?? throw ScriptNameMatching.UnknownSkill(skill);
    }

    public async Task<double> GetCrimeChanceAsync(string crime)
    {
        crime = ScriptNameMatching.RequireName(crime, "crime");
        var config = await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.crime").ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Crime, crime, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("activity-definition-not-found", $"Unknown crime: '{crime}'.");
        return found.SuccessChance;
    }

    public async Task<double> GetReputationAsync(string company)
    {
        company = ScriptNameMatching.RequireName(company, "company");
        var config = await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.work").ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Work, company, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("activity-definition-not-found", $"Unknown company: '{company}'.");
        return found.Reputation;
    }

    public async Task<ScriptJobInfo?> GetJobAsync(string company)
    {
        company = ScriptNameMatching.RequireName(company, "company");
        var config = await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.work").ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Work, company, item => item.Id, item => item.Name);
        if (found is null)
            throw new ScriptApiException("activity-definition-not-found", $"Unknown company: '{company}'.");

        var employed = found.Careers.FirstOrDefault(career => career.IsEmployed);
        return employed is null
            ? null
            : new ScriptJobInfo(found.Id, employed.Id, employed.RankTitle, employed.RankIndex + 1, employed.RankCount);
    }

    public async Task<IReadOnlyList<string>> GetCrimesAsync() =>
        (await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.crime").ConfigureAwait(false))
            .Crime.Select(crime => crime.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetCoursesAsync()
    {
        var config = await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.learn").ConfigureAwait(false);
        return config.Study.Courses.Select(course => course.Id)
            .Concat(config.Training.Courses.Select(course => course.Id))
            .ToArray();
    }

    public async Task<IReadOnlyList<string>> GetCompaniesAsync() =>
        (await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.work").ConfigureAwait(false))
            .Work.Select(company => company.Id).ToArray();

    private async Task<ScriptActivityActionResult> StartCourseAsync(
        bool isTraining, string courseName, string facilityName, string courseLabel, string facilityLabel)
    {
        courseName = ScriptNameMatching.RequireName(courseName, "courseName");
        var config = await core.QueryAsync(new GetActivityConfigurationQuery(), "activities.learn").ConfigureAwait(false);
        var area = isTraining ? config.Training : config.Study;
        var course = ScriptNameMatching.Find(area.Courses, courseName, item => item.Id, item => item.Name);
        if (course is null)
            return new ScriptActivityActionResult(false, $"Unknown {courseLabel}: '{courseName}'.", "activity-definition-not-found");

        CourseOfferView? offer;
        if (string.IsNullOrWhiteSpace(facilityName))
        {
            offer = course.Offers.OrderBy(item => item.CostPerSecond).FirstOrDefault();
            if (offer is null)
                return new ScriptActivityActionResult(false, $"No {facilityLabel} offers '{course.Id}'.");
        }
        else
        {
            var facility = ScriptNameMatching.Find(area.Facilities, facilityName, item => item.Id, item => item.Name);
            if (facility is null)
                return new ScriptActivityActionResult(false, $"Unknown {facilityLabel}: '{facilityName}'.", "activity-definition-not-found");
            offer = course.Offers.FirstOrDefault(item => string.Equals(item.FacilityId, facility.Id, StringComparison.OrdinalIgnoreCase));
            if (offer is null)
                return new ScriptActivityActionResult(false, $"'{course.Id}' is not offered at '{facility.Id}'.");
        }

        return await StartAsync(new StartActivityCommand(
            isTraining ? ActivityArea.Training : ActivityArea.Study,
            course.Id,
            FacilityId: offer.FacilityId,
            Mode: ActivityAttentionMode.Background)).ConfigureAwait(false);
    }

    private async Task<ScriptActivityActionResult> StartAsync(StartActivityCommand command)
    {
        try
        {
            var message = await core.SubmitAsync(command, "The activity could not be started.").ConfigureAwait(false);
            return new ScriptActivityActionResult(true, message);
        }
        catch (ScriptApiException exception)
        {
            return new ScriptActivityActionResult(false, exception.Message, exception.Code);
        }
    }

    private static IReadOnlyDictionary<string, double> EmptyExperience() => new Dictionary<string, double>();
}
