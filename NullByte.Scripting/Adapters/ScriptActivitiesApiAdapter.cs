using NullByte.Core.Content;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Player;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptActivitiesApiAdapter(ScriptApiAdapter core) : IScriptActivitiesApi
{
    public async Task<ScriptActivityActionResult> WorkAsync(string company, string career = "")
    {
        if (string.IsNullOrWhiteSpace(company))
            return new ScriptActivityActionResult(false, "A company name is required.", "invalid-argument");

        var config = await GetCatalogAsync(UnlockIds.ActivitiesWork).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Companies, company, item => item.Id, item => item.Name);
        if (found is null)
            return new ScriptActivityActionResult(false, $"Unknown company: '{company}'.", "activity-definition-not-found");

        CompanyCareerQueryResult? resolvedCareer = null;
        if (!string.IsNullOrWhiteSpace(career))
        {
            resolvedCareer = ScriptNameMatching.Find(found.Careers, career, item => item.Id, item => item.Name);
            if (resolvedCareer is null)
                return new ScriptActivityActionResult(false, $"Unknown career '{career}' at '{found.Id}'.", "activity-career-not-found");
        }

        return await StartAsync(
            new StartCompanyWorkCommand(found.Id, resolvedCareer?.Id, ActivityMode.Background),
            $"Started working at {found.Name}.").ConfigureAwait(false);
    }

    public Task<ScriptActivityActionResult> StudyAsync(string course, string university = "") =>
        StartCourseAsync(isTraining: false, course, university, "course", "university");

    public Task<ScriptActivityActionResult> TrainAsync(string skill, string gym = "") =>
        StartCourseAsync(isTraining: true, skill, gym, "training course", "gym");

    public async Task<ScriptCrimeOutcome> CrimeAsync(string crime)
    {
        if (string.IsNullOrWhiteSpace(crime))
        {
            return new ScriptCrimeOutcome(
                false, false, false, 0d, 0d, EmptyExperience(),
                "A crime name is required.", "invalid-argument");
        }

        var config = await GetCatalogAsync(UnlockIds.ActivitiesCrime).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Crimes, crime, item => item.Id, item => item.Name);
        if (found is null)
        {
            return new ScriptCrimeOutcome(
                false, false, false, 0d, 0d, EmptyExperience(),
                $"Unknown crime: '{crime}'.", "activity-definition-not-found");
        }

        var wait = new CrimeWait(found.Id);
        using var subscription = core.Game.Events.Subscribe(gameEvent => wait.Observe(gameEvent));
        try
        {
            core.CancellationToken.ThrowIfCancellationRequested();
            var result = await core.Game.SendAsync(
                new StartCrimeCommand(found.Id, ActivityMode.Background, Repeat: false),
                core.Actor,
                core.CancellationToken).ConfigureAwait(false);
            core.CancellationToken.ThrowIfCancellationRequested();
            if (!result.IsSuccess)
            {
                return new ScriptCrimeOutcome(
                    false,
                    false,
                    false,
                    found.SuccessChance,
                    0d,
                    EmptyExperience(),
                    result.Message ?? "The crime could not be started.",
                    result.RejectionCode ?? "activity-rejected");
            }

            var outcome = await wait.WaitAsync(core.CancellationToken).ConfigureAwait(false);
            core.CancellationToken.ThrowIfCancellationRequested();
            if (outcome.Completed is { } completed)
            {
                return new ScriptCrimeOutcome(
                    true,
                    true,
                    completed.Succeeded,
                    found.SuccessChance,
                    (double)completed.MoneyAwarded,
                    completed.ExperienceGained.ToDictionary(pair => pair.Key, pair => pair.Value),
                    completed.Succeeded ? "The attempt succeeded." : "The attempt failed.");
            }

            return new ScriptCrimeOutcome(
                true,
                false,
                false,
                found.SuccessChance,
                0d,
                EmptyExperience(),
                "The attempt was stopped before it finished.");
        }
        finally
        {
            wait.Dispose();
        }
    }

    public async Task<bool> StopAsync()
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        var result = await core.Game.SendAsync(
            new StopActivityCommand(),
            core.Actor,
            core.CancellationToken).ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        if (result.IsSuccess)
            return true;
        if (result.RejectionCode == "no-active-activity")
            return false;
        throw new ScriptApiException(
            result.RejectionCode ?? "command-rejected",
            result.Message ?? "The activity could not be stopped.");
    }

    public async Task<ScriptActivityStatus?> GetStatusAsync()
    {
        core.RequireCapability(UnlockIds.ActivitiesManage);
        core.CancellationToken.ThrowIfCancellationRequested();
        var status = core.Game.Current.Activity;
        core.CancellationToken.ThrowIfCancellationRequested();
        if (status is null)
            return null;

        var kind = status.Target switch
        {
            ActivityTarget.Study => "study",
            ActivityTarget.Training => "train",
            ActivityTarget.CompanyWork or ActivityTarget.FactionWork => "work",
            ActivityTarget.Crime => "crime",
            _ => status.Target.GetType().Name.ToLowerInvariant()
        };
        var experience = status.ExperienceGained is null
            ? 0d
            : status.ExperienceGained.Values.Sum();
        var description = status.Target switch
        {
            ActivityTarget.Study or ActivityTarget.Training =>
                $"{status.Label.Name} at {status.Label.Detail}",
            ActivityTarget.CompanyWork =>
                $"{status.Label.Name}, {status.Label.Detail.Split(',').Last().Trim()}",
            _ => status.Label.Name
        };
        return new ScriptActivityStatus(
            kind,
            description,
            status.Mode == ActivityMode.Background,
            status.Elapsed,
            (double)(status.MoneyEarned - status.MoneySpent),
            experience,
            status.Attempts,
            status.Successes);
    }

    public async Task<int> GetSkillLevelAsync(string skill)
    {
        var canonical = ScriptNameMatching.NormalizeSkill(skill) ?? throw ScriptNameMatching.UnknownSkill(skill);
        core.RequireCapability(UnlockIds.ActivitiesManage);
        var profile = await core.QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);
        var found = profile.Skills.FirstOrDefault(item =>
            string.Equals(item.Id, canonical, StringComparison.OrdinalIgnoreCase))
            ?? throw ScriptNameMatching.UnknownSkill(skill);
        return found.Level;
    }

    public async Task<double> GetCrimeChanceAsync(string crime)
    {
        crime = ScriptNameMatching.RequireName(crime, "crime");
        var config = await GetCatalogAsync(UnlockIds.ActivitiesManage).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Crimes, crime, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("activity-definition-not-found", $"Unknown crime: '{crime}'.");
        return found.SuccessChance;
    }

    public async Task<double> GetReputationAsync(string company)
    {
        company = ScriptNameMatching.RequireName(company, "company");
        var config = await GetCatalogAsync(UnlockIds.ActivitiesManage).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Companies, company, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("activity-definition-not-found", $"Unknown company: '{company}'.");
        return found.Reputation;
    }

    public async Task<ScriptJobInfo?> GetJobAsync(string company)
    {
        company = ScriptNameMatching.RequireName(company, "company");
        var config = await GetCatalogAsync(UnlockIds.ActivitiesManage).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Companies, company, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("activity-definition-not-found", $"Unknown company: '{company}'.");
        if (!found.IsEmployed)
            return null;
        var career = found.Careers.FirstOrDefault(item =>
            string.Equals(item.Id, found.CurrentCareerId, StringComparison.OrdinalIgnoreCase));
        if (career is null || career.Ranks.IsDefaultOrEmpty)
            return null;

        var heldRankIndex = -1;
        for (var index = 0; index < career.Ranks.Length; index++)
        {
            if (string.Equals(career.Ranks[index].Id, found.CurrentRankId, StringComparison.OrdinalIgnoreCase))
            {
                heldRankIndex = index;
                break;
            }
        }

        var profile = await core.QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);
        var levels = profile.Skills.IsDefaultOrEmpty
            ? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            : profile.Skills.ToDictionary(item => item.Id, item => item.Level, StringComparer.OrdinalIgnoreCase);
        var qualifiedRankIndex = -1;
        for (var index = 0; index < career.Ranks.Length; index++)
        {
            var candidate = career.Ranks[index];
            if (found.Reputation < candidate.RequiredCompanyReputation)
                break;
            var missingSkill = false;
            foreach (var (skillId, requiredLevel) in candidate.RequiredSkills)
            {
                if (levels.GetValueOrDefault(skillId) < requiredLevel)
                {
                    missingSkill = true;
                    break;
                }
            }

            if (missingSkill)
                break;
            qualifiedRankIndex = index;
        }

        var rankIndex = Math.Max(qualifiedRankIndex, heldRankIndex);
        if (rankIndex < 0)
            return null;
        var rank = career.Ranks[rankIndex];
        return new ScriptJobInfo(found.Id, career.Id, rank.Name, rankIndex + 1, career.Ranks.Length);
    }

    public async Task<IReadOnlyList<string>> GetCrimesAsync() =>
        (await GetCatalogAsync(UnlockIds.ActivitiesManage).ConfigureAwait(false))
            .Crimes.Select(crime => crime.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetCoursesAsync() =>
        (await GetCatalogAsync(UnlockIds.ActivitiesManage).ConfigureAwait(false))
            .Courses.Select(course => course.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetCompaniesAsync() =>
        (await GetCatalogAsync(UnlockIds.ActivitiesManage).ConfigureAwait(false))
            .Companies.Select(company => company.Id).ToArray();

    private async Task<ScriptActivityActionResult> StartCourseAsync(
        bool isTraining,
        string courseName,
        string facilityName,
        string courseLabel,
        string facilityLabel)
    {
        courseName = ScriptNameMatching.RequireName(courseName, "courseName");
        var config = await GetCatalogAsync(UnlockIds.ActivitiesLearn).ConfigureAwait(false);
        var expectedKind = isTraining ? FacilityKind.Gym : FacilityKind.University;
        var course = ScriptNameMatching.Find(
            config.Courses.Where(item => item.Kind == expectedKind),
            courseName,
            item => item.Id,
            item => item.Name);
        if (course is null)
        {
            return new ScriptActivityActionResult(
                false,
                $"Unknown {courseLabel}: '{courseName}'.",
                "activity-definition-not-found");
        }

        CourseOfferQueryResult? offer;
        if (string.IsNullOrWhiteSpace(facilityName))
        {
            offer = course.Offers.IsDefaultOrEmpty
                ? null
                : course.Offers.OrderBy(item => item.CostPerSecond).First();
            if (offer is null)
            {
                return new ScriptActivityActionResult(
                    false,
                    $"No {facilityLabel} offers '{course.Id}'.",
                    "activity-definition-not-found");
            }
        }
        else
        {
            var facility = ScriptNameMatching.Find(
                config.Facilities.Where(item => item.Kind == expectedKind),
                facilityName,
                item => item.Id,
                item => item.Name);
            if (facility is null)
            {
                return new ScriptActivityActionResult(
                    false,
                    $"Unknown {facilityLabel}: '{facilityName}'.",
                    "activity-definition-not-found");
            }

            offer = course.Offers.FirstOrDefault(item =>
                string.Equals(item.FacilityId, facility.Id, StringComparison.OrdinalIgnoreCase));
            if (offer is null)
            {
                return new ScriptActivityActionResult(
                    false,
                    $"'{course.Id}' is not offered at '{facility.Id}'.",
                    "activity-definition-not-found");
            }
        }

        if (isTraining)
        {
            return await StartAsync(
                new StartTrainingCommand(course.Id, offer.FacilityId, ActivityMode.Background),
                $"Started training {course.Name}.").ConfigureAwait(false);
        }

        return await StartAsync(
            new StartStudyCommand(course.Id, offer.FacilityId, ActivityMode.Background),
            $"Started studying {course.Name}.").ConfigureAwait(false);
    }

    private async Task<ScriptActivityActionResult> StartAsync<TResult>(
        NullByte.Core.Contracts.ICommand<TResult> command,
        string successMessage)
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        try
        {
            var result = await core.Game.SendAsync(command, core.Actor, core.CancellationToken).ConfigureAwait(false);
            core.CancellationToken.ThrowIfCancellationRequested();
            return result.IsSuccess
                ? new ScriptActivityActionResult(true, successMessage)
                : new ScriptActivityActionResult(
                    false,
                    result.Message ?? "The activity could not be started.",
                    result.RejectionCode ?? "activity-rejected");
        }
        catch (ScriptApiException exception)
        {
            return new ScriptActivityActionResult(false, exception.Message, exception.Code);
        }
    }

    private Task<ActivityCatalogQueryResult> GetCatalogAsync(string requiredCapability) =>
        core.QueryAsync(new GetActivityCatalogQuery(), requiredCapability);

    private static IReadOnlyDictionary<string, double> EmptyExperience() =>
        new Dictionary<string, double>(StringComparer.Ordinal);

    private sealed class CrimeWait(string crimeId) : IDisposable
    {
        private readonly object gate = new();
        private readonly TaskCompletionSource<CrimeOutcome> resolution =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private bool disposed;

        public void Observe(NullByte.Core.Contracts.GameEvent gameEvent)
        {
            lock (gate)
            {
                if (resolution.Task.IsCompleted)
                    return;
                if (gameEvent is CrimeCompleted completed &&
                    string.Equals(completed.CrimeId, crimeId, StringComparison.OrdinalIgnoreCase))
                {
                    resolution.TrySetResult(new CrimeOutcome(completed, null));
                    return;
                }

                if (gameEvent is ActivityStopped stopped &&
                    stopped.Reason != ActivityStopReason.Completed &&
                    stopped.Target is ActivityTarget.Crime target &&
                    string.Equals(target.CrimeId, crimeId, StringComparison.OrdinalIgnoreCase))
                {
                    resolution.TrySetResult(new CrimeOutcome(null, stopped));
                }
            }
        }

        public Task<CrimeOutcome> WaitAsync(CancellationToken cancellationToken) =>
            resolution.Task.WaitAsync(cancellationToken);

        public void Dispose()
        {
            lock (gate)
            {
                if (disposed)
                    return;
                disposed = true;
                resolution.TrySetCanceled();
            }
        }
    }

    private sealed record CrimeOutcome(CrimeCompleted? Completed, ActivityStopped? Stopped);
}
