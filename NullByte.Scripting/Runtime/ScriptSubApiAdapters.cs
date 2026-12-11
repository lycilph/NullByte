using NullByte.Core.Files;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Runtime;

internal static class ScriptNameMatching
{
    public static bool Matches(string? candidate, string key) =>
        !string.IsNullOrWhiteSpace(candidate) &&
        string.Equals(candidate.Trim(), key.Trim(), StringComparison.OrdinalIgnoreCase);

    public static T? Find<T>(IEnumerable<T> items, string? key, Func<T, string> id, Func<T, string> name)
        where T : class =>
        string.IsNullOrWhiteSpace(key)
            ? null
            : items.FirstOrDefault(item => Matches(id(item), key) || Matches(name(item), key));

    private static readonly string[] SkillNames =
        ["Hacking", "Strength", "Defense", "Dexterity", "Agility", "Charisma"];

    /// <returns>The canonical skill name (for example <c>Hacking</c>), or null when unknown.</returns>
    public static string? NormalizeSkill(string? skill)
    {
        if (string.IsNullOrWhiteSpace(skill))
            return null;
        var trimmed = skill.Trim();
        var normalized = char.ToUpperInvariant(trimmed[0]) + trimmed[1..].ToLowerInvariant();
        return SkillNames.Contains(normalized, StringComparer.OrdinalIgnoreCase)
            ? SkillNames.First(name => string.Equals(name, normalized, StringComparison.OrdinalIgnoreCase))
            : null;
    }

    public static ScriptApiException UnknownSkill(string skill) =>
        new("unknown-skill", $"Unknown skill '{skill}'. Expected one of: hacking, strength, defense, dexterity, agility, charisma.");

    public static string RequireName(string? value, string label) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ScriptApiException("invalid-argument", $"A {label} is required.")
            : value.Trim();
}

internal sealed class ScriptPlayerApiAdapter(ScriptApiAdapter core) : IScriptPlayerApi
{
    public decimal Money
    {
        get
        {
            core.CancellationToken.ThrowIfCancellationRequested();
            return core.Game.Current.PlayerMoney;
        }
    }

    public async Task<ScriptSkillsInfo> GetSkillsAsync()
    {
        var progress = await core.QueryAsync(new GetSkillProgressQuery()).ConfigureAwait(false);
        var experience = core.Game.Current.SkillExperience;

        ScriptSkillInfo Skill(string name)
        {
            var view = progress.Skills.FirstOrDefault(item => string.Equals(item.Skill, name, StringComparison.OrdinalIgnoreCase));
            var level = view?.Level ?? core.Game.Current.SkillLevels.GetValueOrDefault(name, 1);
            return new ScriptSkillInfo(level, experience.GetValueOrDefault(name));
        }

        return new ScriptSkillsInfo(
            Skill("Hacking"), Skill("Strength"), Skill("Defense"),
            Skill("Dexterity"), Skill("Agility"), Skill("Charisma"));
    }
}

internal sealed class ScriptFilesApiAdapter(ScriptApiAdapter core) : IScriptFilesApi
{
    public async Task<IReadOnlyList<string>> ListAsync(string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        var result = await core.SubmitAsync(
            new ServerFileCommand(ServerFileOperationKind.List, server.Id, ""),
            "The file listing could not be completed.").ConfigureAwait(false);
        return result.Entries.ToArray();
    }

    public async Task<string?> ReadAsync(string filename, string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        try
        {
            var result = await core.SubmitAsync(
                new ServerFileCommand(ServerFileOperationKind.Read, server.Id, filename),
                "The file could not be read.").ConfigureAwait(false);
            return result.Content;
        }
        catch (ScriptApiException exception) when (exception.Code is "file-not-found" or "path-is-directory" or "invalid-file-path")
        {
            return null;
        }
    }

    public async Task<bool> WriteAsync(string filename, string content, string hostname = "")
    {
        if (content is null)
            throw new ScriptApiException("invalid-argument", "File content cannot be null.");
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Write, server.Id, filename, Content: content)).ConfigureAwait(false);
    }

    public async Task<bool> DeleteAsync(string filename, string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Delete, server.Id, filename)).ConfigureAwait(false);
    }

    public async Task<bool> MoveAsync(string sourceFilename, string destinationFilename, string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Move, server.Id, sourceFilename,
            DestinationPath: destinationFilename)).ConfigureAwait(false);
    }

    public async Task<bool> CopyAsync(string sourceHostname, string destinationHostname, IReadOnlyList<string> files)
    {
        if (files is null)
            throw new ScriptApiException("invalid-argument", "A file list is required.");
        var source = await core.ResolveServerAsync(sourceHostname).ConfigureAwait(false);
        var destination = await core.ResolveServerAsync(destinationHostname).ConfigureAwait(false);
        return await TrySubmitAsync(new ServerFileCommand(
            ServerFileOperationKind.Copy, source.Id, "",
            DestinationServerId: destination.Id,
            Paths: System.Collections.Immutable.ImmutableArray.CreateRange(files))).ConfigureAwait(false);
    }

    private async Task<bool> TrySubmitAsync(ServerFileCommand command)
    {
        try
        {
            await core.SubmitAsync(command, "The file operation could not be completed.").ConfigureAwait(false);
            return true;
        }
        catch (ScriptApiException exception) when (exception.Code is
            "file-not-found" or "file-exists" or "path-is-directory" or
            "invalid-file-path" or "missing-file-content" or "file-operation-failed")
        {
            return false;
        }
    }
}

internal sealed class ScriptBotnetApiAdapter(ScriptApiAdapter core) : IScriptBotnetApi
{
    public async Task<int> NumberOfNodesAsync() =>
        (await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false)).NodeCount;

    public async Task<ScriptBotnetPurchaseResult> PurchaseNodeAsync()
    {
        try
        {
            var result = await core.SubmitAsync(new PurchaseBotnetNodeCommand(), "The botnet purchase could not be completed.").ConfigureAwait(false);
            return Map(result);
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    public async Task<ScriptBotnetNodeInfo> GetNodeStatsAsync(int nodeIndex)
    {
        var node = await GetNodeAsync(nodeIndex).ConfigureAwait(false);
        return new ScriptBotnetNodeInfo(node.Level, node.Ram, node.Cores, node.ProductionPerSecond);
    }

    public async Task<decimal?> GetNextNodeCostAsync()
    {
        var state = await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false);
        // The query uses decimal.MaxValue as its out-of-range sentinel.
        return state.NextNodeCost == decimal.MaxValue ? null : state.NextNodeCost;
    }

    public async Task<decimal?> GetLevelUpgradeCostAsync(int nodeIndex) =>
        (await TryGetNodeAsync(nodeIndex).ConfigureAwait(false))?.LevelUpgradeCost;

    public async Task<decimal?> GetRamUpgradeCostAsync(int nodeIndex) =>
        (await TryGetNodeAsync(nodeIndex).ConfigureAwait(false))?.RamUpgradeCost;

    public async Task<decimal?> GetCoreUpgradeCostAsync(int nodeIndex) =>
        (await TryGetNodeAsync(nodeIndex).ConfigureAwait(false))?.CoresUpgradeCost;

    public Task<ScriptBotnetPurchaseResult> UpgradeLevelAsync(int nodeIndex) =>
        UpgradeAsync(nodeIndex, BotnetUpgradeType.Level);

    public Task<ScriptBotnetPurchaseResult> UpgradeRamAsync(int nodeIndex) =>
        UpgradeAsync(nodeIndex, BotnetUpgradeType.Ram);

    public Task<ScriptBotnetPurchaseResult> UpgradeCoreAsync(int nodeIndex) =>
        UpgradeAsync(nodeIndex, BotnetUpgradeType.Cores);

    private async Task<ScriptBotnetPurchaseResult> UpgradeAsync(int nodeIndex, BotnetUpgradeType upgradeType)
    {
        try
        {
            var result = await core.SubmitAsync(
                new UpgradeBotnetNodeCommand(nodeIndex, upgradeType),
                "The botnet upgrade could not be completed.").ConfigureAwait(false);
            return Map(result);
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    private async Task<BotnetNodeView> GetNodeAsync(int nodeIndex)
    {
        var state = await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false);
        return state.Nodes.FirstOrDefault(node => node.Index == nodeIndex)
            ?? throw new ScriptApiException("index-out-of-range", $"There is no botnet node at index {nodeIndex}.");
    }

    private async Task<BotnetNodeView?> TryGetNodeAsync(int nodeIndex)
    {
        var state = await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false);
        return state.Nodes.FirstOrDefault(node => node.Index == nodeIndex);
    }

    private static ScriptBotnetPurchaseResult Map(BotnetPurchaseResult result) =>
        new(result.Succeeded, result.FailureMessage, result.Cost, result.NodeIndex);

    private static ScriptBotnetPurchaseResult Failed(string message, string code) =>
        new(false, message, 0m, -1, code);
}

internal sealed class ScriptCloudApiAdapter(ScriptApiAdapter core) : IScriptCloudApi
{
    public async Task<IReadOnlyList<ScriptCloudServerInfo>> GetServersAsync()
    {
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        return state.Servers.Select(Map).ToArray();
    }

    public async Task<ScriptCloudServerInfo?> GetServerAsync(string hostname)
    {
        hostname = ScriptNameMatching.RequireName(hostname, "hostname");
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        var server = state.Servers.FirstOrDefault(item => ScriptNameMatching.Matches(item.Hostname, hostname));
        return server is null ? null : Map(server);
    }

    public async Task<decimal?> GetServerCostAsync(int ram = 8)
    {
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        var index = state.RamTiers.IndexOf(ram);
        if (index < 0)
            throw new ScriptApiException("invalid-ram-tier", $"RAM tier {ram}GB is not supported. Supported tiers: {string.Join(", ", state.RamTiers)}GB.");
        return state.PurchaseCosts[index];
    }

    public async Task<decimal?> GetUpgradeCostAsync(string hostname)
    {
        hostname = ScriptNameMatching.RequireName(hostname, "hostname");
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        var server = state.Servers.FirstOrDefault(item => ScriptNameMatching.Matches(item.Hostname, hostname));
        return server?.NextUpgradeCost;
    }

    public async Task<ScriptCloudActionResult> PurchaseAsync(string hostname, int ram = 8)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return Failed("A hostname is required.", "invalid-argument");
        try
        {
            var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
            if (!state.RamTiers.Contains(ram))
                return Failed($"RAM tier {ram}GB is not supported. Supported tiers: {string.Join(", ", state.RamTiers)}GB.", "invalid-ram-tier");

            var result = await core.SubmitAsync(
                new PurchaseCloudServerCommand(hostname.Trim(), ram),
                "The cloud server purchase could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true, string.Empty, result.Cost,
                new ScriptCloudServerInfo(result.Hostname, result.RamGb, core.UsedRamOrZero(result.ServerId)));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    public async Task<ScriptCloudActionResult> UpgradeAsync(string hostname)
    {
        var server = await FindAsync(hostname).ConfigureAwait(false);
        if (server is null)
            return Failed($"Unknown cloud server: '{hostname}'.", "server-not-found");

        try
        {
            var result = await core.SubmitAsync(
                new UpgradeCloudServerCommand(server.Id),
                "The cloud server upgrade could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true, string.Empty, result.Cost,
                new ScriptCloudServerInfo(result.Hostname, result.RamGb, core.UsedRamOrZero(result.ServerId)));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    public async Task<ScriptCloudActionResult> RenameAsync(string hostname, string newHostname)
    {
        if (string.IsNullOrWhiteSpace(newHostname))
            return Failed("A new hostname is required.", "invalid-argument");
        var server = await FindAsync(hostname).ConfigureAwait(false);
        if (server is null)
            return Failed($"Unknown cloud server: '{hostname}'.", "server-not-found");

        try
        {
            var result = await core.SubmitAsync(
                new RenameCloudServerCommand(server.Id, newHostname.Trim()),
                "The cloud server rename could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true, string.Empty, result.Cost,
                new ScriptCloudServerInfo(result.Hostname, result.RamGb, core.UsedRamOrZero(result.ServerId)));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    private async Task<CloudServerView?> FindAsync(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return null;
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        return state.Servers.FirstOrDefault(item => ScriptNameMatching.Matches(item.Hostname, hostname));
    }

    private ScriptCloudServerInfo Map(CloudServerView server) =>
        new(server.Hostname, server.RamGb, core.UsedRamOrZero(server.Id));

    private static ScriptCloudActionResult Failed(string message, string code = "") =>
        new(false, message, 0m, null, code);
}

internal static class ScriptApiAdapterCloudExtensions
{
    /// <summary>Used RAM by server identity (rename-safe), or 0 when no launcher is composed.</summary>
    public static double UsedRamOrZero(this ScriptApiAdapter core, Guid serverId)
    {
        try
        {
            return core.RequireLauncher().GetUsedRam(serverId);
        }
        catch (ScriptApiException)
        {
            return 0;
        }
    }
}

internal sealed class ScriptActivitiesApiAdapter(ScriptApiAdapter core) : IScriptActivitiesApi
{
    public async Task<ScriptActivityActionResult> WorkAsync(string company, string career = "")
    {
        if (string.IsNullOrWhiteSpace(company))
            return new ScriptActivityActionResult(false, "A company name is required.", "invalid-argument");

        var config = await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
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

        var config = await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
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
            state = await core.QueryAsync(new GetActivityStateQuery()).ConfigureAwait(false);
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
        var config = await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Crime, crime, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("activity-definition-not-found", $"Unknown crime: '{crime}'.");
        return found.SuccessChance;
    }

    public async Task<double> GetReputationAsync(string company)
    {
        company = ScriptNameMatching.RequireName(company, "company");
        var config = await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Work, company, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("activity-definition-not-found", $"Unknown company: '{company}'.");
        return found.Reputation;
    }

    public async Task<ScriptJobInfo?> GetJobAsync(string company)
    {
        company = ScriptNameMatching.RequireName(company, "company");
        var config = await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(config.Work, company, item => item.Id, item => item.Name);
        if (found is null)
            throw new ScriptApiException("activity-definition-not-found", $"Unknown company: '{company}'.");

        var employed = found.Careers.FirstOrDefault(career => career.IsEmployed);
        return employed is null
            ? null
            : new ScriptJobInfo(found.Id, employed.Id, employed.RankTitle, employed.RankIndex + 1, employed.RankCount);
    }

    public async Task<IReadOnlyList<string>> GetCrimesAsync() =>
        (await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false))
            .Crime.Select(crime => crime.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetCoursesAsync()
    {
        var config = await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
        return config.Study.Courses.Select(course => course.Id)
            .Concat(config.Training.Courses.Select(course => course.Id))
            .ToArray();
    }

    public async Task<IReadOnlyList<string>> GetCompaniesAsync() =>
        (await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false))
            .Work.Select(company => company.Id).ToArray();

    private async Task<ScriptActivityActionResult> StartCourseAsync(
        bool isTraining, string courseName, string facilityName, string courseLabel, string facilityLabel)
    {
        courseName = ScriptNameMatching.RequireName(courseName, "courseName");
        var config = await core.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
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

internal sealed class ScriptFactionsApiAdapter(ScriptApiAdapter core) : IScriptFactionsApi
{
    public async Task<IReadOnlyList<string>> GetFactionsAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Factions.Select(faction => faction.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetInvitationsAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Factions
            .Where(faction => faction.IsInvited && !faction.IsJoined)
            .Select(faction => faction.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetJoinedAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Factions
            .Where(faction => faction.IsJoined)
            .Select(faction => faction.Id).ToArray();

    public async Task<ScriptFactionInfo?> GetInfoAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var state = await GetStateAsync().ConfigureAwait(false);
        var found = Find(state, faction);
        return found is null ? null : Map(found);
    }

    public async Task<double> GetReputationAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var found = Find(await GetStateAsync().ConfigureAwait(false), faction)
            ?? throw new ScriptApiException("unknown-faction", $"Unknown faction: '{faction}'.");
        return found.Reputation;
    }

    public async Task<double> GetFavorAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var found = Find(await GetStateAsync().ConfigureAwait(false), faction)
            ?? throw new ScriptApiException("unknown-faction", $"Unknown faction: '{faction}'.");
        return found.Favor;
    }

    private async Task<FactionStateView> GetStateAsync() =>
        await core.QueryAsync(new GetFactionStateQuery()).ConfigureAwait(false);

    private static FactionStandingView? Find(FactionStateView state, string faction) =>
        ScriptNameMatching.Find(state.Factions, faction, item => item.Id, item => item.Name);

    private static ScriptFactionInfo Map(FactionStandingView faction) => new(
        faction.Id,
        faction.Description,
        faction.IsJoined,
        faction.IsInvited && !faction.IsJoined,
        faction.Reputation,
        faction.Favor,
        faction.WorkKinds.ToArray(),
        faction.Enemies.IsDefaultOrEmpty ? [] : faction.Enemies.ToArray());
}

internal sealed class ScriptAugmentationsApiAdapter(ScriptApiAdapter core) : IScriptAugmentationsApi
{
    public async Task<IReadOnlyList<string>> GetAugmentationsAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Offers.Select(offer => offer.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetInstalledAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Installed.Keys.ToArray();

    public async Task<IReadOnlyList<string>> GetQueuedAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Queue.ToArray();

    public async Task<IReadOnlyList<string>> GetOfferedAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var state = await GetStateAsync().ConfigureAwait(false);
        var factionState = await core.QueryAsync(new GetFactionStateQuery()).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(factionState.Factions, faction, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("unknown-faction", $"Unknown faction: '{faction}'.");
        return state.Offers
            .Where(offer => string.Equals(offer.SellerFactionId, found.Id, StringComparison.OrdinalIgnoreCase))
            .Select(offer => offer.Id)
            .ToArray();
    }

    public async Task<ScriptAugmentationInfo?> GetInfoAsync(string augmentation)
    {
        augmentation = ScriptNameMatching.RequireName(augmentation, "augmentation");
        var state = await GetStateAsync().ConfigureAwait(false);
        var found = Find(state, augmentation);
        return found is null ? null : Map(found);
    }

    public async Task<decimal> GetPriceAsync(string augmentation)
    {
        augmentation = ScriptNameMatching.RequireName(augmentation, "augmentation");
        var found = Find(await GetStateAsync().ConfigureAwait(false), augmentation)
            ?? throw new ScriptApiException("unknown-augmentation", $"Unknown augmentation: '{augmentation}'.");
        return found.Price;
    }

    public async Task<double> GetReputationRequirementAsync(string augmentation)
    {
        augmentation = ScriptNameMatching.RequireName(augmentation, "augmentation");
        var found = Find(await GetStateAsync().ConfigureAwait(false), augmentation)
            ?? throw new ScriptApiException("unknown-augmentation", $"Unknown augmentation: '{augmentation}'.");
        return found.ReputationRequired;
    }

    public async Task<int> GetInstallCountAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).InstallCount;

    private async Task<AugmentationStateView> GetStateAsync() =>
        await core.QueryAsync(new GetAugmentationStateQuery()).ConfigureAwait(false);

    private static AugmentationOfferView? Find(AugmentationStateView state, string augmentation) =>
        ScriptNameMatching.Find(state.Offers, augmentation, item => item.Id, item => item.Name);

    private static ScriptAugmentationInfo Map(AugmentationOfferView offer) => new(
        offer.Id,
        offer.Description,
        string.IsNullOrWhiteSpace(offer.SellerFactionId) ? [] : [offer.SellerFactionId],
        offer.Price,
        offer.ReputationRequired,
        offer.Prerequisites.ToArray(),
        offer.Effects.ToDictionary(item => item.Key, item => item.Value),
        offer.InstalledLevel,
        offer.QueuedCount,
        offer.Repeatable);
}
