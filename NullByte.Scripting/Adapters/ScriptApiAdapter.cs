using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.ScriptApi;
using NullByte.Scripting.Runtime;
using ApiProcessInfo = NullByte.ScriptApi.ScriptProcessInfo;
using CoreProcessInfo = NullByte.Core.Scripting.ScriptProcessInfo;

namespace NullByte.Scripting.Adapters;

/// <summary>
/// Adapts <see cref="IScriptApi"/> calls to typed Core commands and queries on
/// the game pinned at run start, as <c>Actor.Script(id)</c>. A launched
/// process additionally carries its host server (the default target), its
/// launch thread count (the minimum threads for timed server actions) and a
/// script launcher for <c>nb.Process</c> calls.
/// </summary>
internal sealed class ScriptApiAdapter(
    IGame game,
    IGameQueries? queries,
    Actor actor,
    CancellationToken cancellationToken,
    Action<string> print,
    string? hostHostname = null,
    int processThreads = 1,
    IScriptLauncher? launcher = null,
    IDictionary<string, object?>? storage = null,
    IReadOnlyList<string>? args = null) : IScriptApi
{
    private readonly IDictionary<string, object?> storageDictionary =
        storage ?? new ScriptStorageDictionary();
    private readonly IReadOnlyList<string> arguments = Array.AsReadOnly(args?.ToArray() ?? []);

    private IScriptPlayerApi? player;
    private IScriptFilesApi? files;
    private IScriptBotnetApi? botnet;
    private IScriptCloudApi? cloud;
    private IScriptActivitiesApi? activities;
    private IScriptFactionsApi? factions;
    private IScriptAugmentationsApi? augmentations;
    private IScriptServerApi? server;
    private IScriptNetworkApi? network;
    private IScriptProcessApi? process;

    public IScriptPlayerApi Player => player ??= new ScriptPlayerApiAdapter(this);

    public IScriptFilesApi Files => files ??= new ScriptFilesApiAdapter(this);

    public IScriptBotnetApi Botnet => botnet ??= new ScriptBotnetApiAdapter(this);

    public IScriptCloudApi Cloud => cloud ??= new ScriptCloudApiAdapter(this);

    public IScriptActivitiesApi Activities => activities ??= new ScriptActivitiesApiAdapter(this);

    public IScriptFactionsApi Factions => factions ??= new ScriptFactionsApiAdapter(this);

    public IScriptAugmentationsApi Augmentations => augmentations ??= new ScriptAugmentationsApiAdapter(this);

    public IScriptServerApi Server => server ??= new ScriptServerApiAdapter(this);

    public IScriptNetworkApi Network => network ??= new ScriptNetworkApiAdapter(this);

    public IScriptProcessApi Process => process ??= new ScriptProcessApiAdapter(this);

    public IReadOnlyList<string> Args => arguments;

    public IDictionary<string, object?> Storage => storageDictionary;

    internal IGame Game => game;

    internal CancellationToken CancellationToken => cancellationToken;

    internal IGameQueries? QueriesOrNull => queries;
    public void Print(object? value)
    {
        cancellationToken.ThrowIfCancellationRequested();
        print(value?.ToString() ?? string.Empty);
    }

    public async Task SleepAsync(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
            throw new ScriptApiException("invalid-duration", "Sleep duration must be positive.");

        await SubmitAsync(new SleepCommand(duration), "The sleep could not be completed.").ConfigureAwait(false);
    }

    public async Task<ScriptHackResult> HackAsync(string hostname = "", int threads = 1)
    {
        var result = await SubmitAsync(
            new HackCommand(TargetOrNull(hostname), EffectiveThreads(threads)),
            "The hack command could not be completed.").ConfigureAwait(false);
        return new ScriptHackResult(
            result.Succeeded,
            result.MoneyTransferred,
            result.SecurityAfter,
            result.TargetHostname);
    }

    public async Task<ScriptGrowResult> GrowAsync(string hostname = "", int threads = 1)
    {
        var result = await SubmitAsync(
            new GrowCommand(TargetOrNull(hostname), EffectiveThreads(threads)),
            "The grow command could not be completed.").ConfigureAwait(false);
        return new ScriptGrowResult(
            result.MoneyGrown,
            result.SecurityAfter,
            result.TargetHostname);
    }

    public async Task<ScriptWeakenResult> WeakenAsync(string hostname = "", int threads = 1)
    {
        var result = await SubmitAsync(
            new WeakenCommand(TargetOrNull(hostname), EffectiveThreads(threads)),
            "The weaken command could not be completed.").ConfigureAwait(false);
        return new ScriptWeakenResult(
            result.SecurityReduced,
            result.SecurityAfter,
            result.TargetHostname);
    }

    public async Task<ScriptBackdoorResult> BackdoorAsync(string hostname = "")
    {
        var result = await SubmitAsync(
            new BackdoorCommand(TargetOrNull(hostname)),
            "The backdoor command could not be completed.").ConfigureAwait(false);
        return new ScriptBackdoorResult(result.TargetHostname);
    }

    public async Task<ScriptNukeResult> NukeAsync(string hostname = "")
    {
        var result = await SubmitAsync(
            new NukeCommand(TargetOrNull(hostname)),
            "The nuke command could not be completed.").ConfigureAwait(false);
        return new ScriptNukeResult(result.Hostname);
    }

    public async Task<ScriptOpenPortResult> OpenPortAsync(string port, string hostname = "")
    {
        if (string.IsNullOrWhiteSpace(port))
            throw new ScriptApiException("unknown-port", "A port such as 'ssh' is required.");

        var result = await SubmitAsync(
            new OpenServerPortCommand(port, TargetOrNull(hostname)),
            "The open-port command could not be completed.").ConfigureAwait(false);
        return new ScriptOpenPortResult(
            result.Hostname,
            result.Port.ToLowerInvariant(),
            result.OpenedPorts,
            result.RequiredPorts);
    }

    public async Task<ScriptConnectResult> ConnectAsync(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            throw new ScriptApiException("invalid-target", "A server hostname is required.");

        RequireCapability("network.connect");
        var result = await SubmitAsync(
            new ConnectCommand(hostname.Trim()),
            "The connect command could not be completed.").ConfigureAwait(false);
        return new ScriptConnectResult(result.Hostname);
    }

    public async Task<IReadOnlyList<string>> ScanAsync(string hostname = "")
    {
        RequireCapability("network.scan");
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        if (server.ConnectedDiscoveredServerIds.IsDefaultOrEmpty)
            return [];

        var overview = await QueryAsync(new GetNetworkOverviewQuery()).ConfigureAwait(false);
        var hostnamesById = overview.DiscoveredServers.ToDictionary(summary => summary.Id, summary => summary.Hostname);
        return server.ConnectedDiscoveredServerIds
            .Select(id => hostnamesById.GetValueOrDefault(id))
            .Where(name => name is not null)
            .Select(name => name!)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<decimal> GetServerMoneyAvailableAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).Money;

    public async Task<decimal> GetServerMaxMoneyAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).MaximumMoney;

    public async Task<double> GetServerSecurityLevelAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).Security;

    public async Task<double> GetServerMinSecurityLevelAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).MinimumSecurity;

    public async Task<int> GetServerRequiredHackingLevelAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).RequiredHackingLevel;

    public async Task<int> GetServerNumPortsRequiredAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).RequiredPorts;

    public async Task<IReadOnlyList<ScriptPortStatus>> GetServerPortsAsync(string hostname = "")
    {
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        var opened = server.OpenedPorts.IsDefault
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : server.OpenedPorts.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (server.SupportedPorts.IsDefaultOrEmpty)
            return [];
        return server.SupportedPorts
            .Select(port => new ScriptPortStatus(port.ToLowerInvariant(), opened.Contains(port)))
            .ToArray();
    }

    public async Task<double> GetServerMaxRamAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).RamGb;

    public async Task<double> GetServerUsedRamAsync(string hostname = "")
    {
        RequireCapability("scripts.inspect");
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        return launcher?.GetUsedRam(server.Hostname) ?? 0d;
    }

    public async Task<bool> HasRootAccessAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).HasRootAccess;

    public async Task<int> RunAsync(string filename, params string[] args)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        ArgumentNullException.ThrowIfNull(args);
        RequireCapability("scripts.execute");
        var launcher = RequireLauncher();

        var host = hostHostname ?? (await ResolveServerAsync("").ConfigureAwait(false)).Hostname;
        var result = await launcher.StartAsync(host, filename, args, processThreads, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return result.Succeeded ? result.Pid : 0;
    }

    public async Task<int> ExecAsync(string filename, string hostname, params string[] args)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        ArgumentNullException.ThrowIfNull(args);
        if (string.IsNullOrWhiteSpace(hostname))
            throw new ScriptApiException("server-not-found", "Exec requires a target hostname.");

        RequireCapability("scripts.execute");
        var launcher = RequireLauncher();
        var result = await launcher.StartAsync(hostname.Trim(), filename, args, processThreads, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return result.Succeeded ? result.Pid : 0;
    }

    public async Task<IReadOnlyList<ApiProcessInfo>> PsAsync(string hostname = "")
    {
        RequireCapability("scripts.inspect");
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        return RequireLauncher().ProcessesRunning(server.Hostname)
            .Select(Map)
            .ToArray();
    }

    public bool Kill(int pid)
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireCapability("scripts.control");
        return RequireLauncher().Kill(pid);
    }

    public int KillAll()
    {
        cancellationToken.ThrowIfCancellationRequested();
        RequireCapability("scripts.control");
        return RequireLauncher().KillAll();
    }

    public async Task<bool> ScriptRunningAsync(string filename, string hostname = "")
    {
        RequireCapability("scripts.inspect");
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        return RequireLauncher().ScriptRunning(filename, server.Hostname);
    }

    public async Task<double> GetScriptRamAsync(string filename, string hostname = "")
    {
        RequireCapability("scripts.inspect");
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        return await RequireLauncher().GetScriptRamAsync(filename, server.Hostname, cancellationToken).ConfigureAwait(false);
    }

    internal async Task<ServerDetailsView> ResolveServerAsync(string hostname)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var effective = string.IsNullOrWhiteSpace(hostname) ? hostHostname : hostname.Trim();
        if (effective is null)
        {
            var profile = await QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);
            if (profile.CurrentServerId is not { } currentServerId)
                throw new ScriptApiException("not-connected", "You are not connected to a server.");

            var current = await QueryAsync(new GetServerDetailsQuery(currentServerId)).ConfigureAwait(false);
            return current
                ?? throw new ScriptApiException("server-not-found", "The current server could not be found.");
        }

        var details = await QueryAsync(new GetServerDetailsByHostnameQuery(effective)).ConfigureAwait(false);
        return details
            ?? throw new ScriptApiException(
                "server-not-found",
                $"Server '{effective}' does not exist or has not been discovered.");
    }

    internal async Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, string? capabilityOverride = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (queries is null)
            throw new ScriptApiException("query-not-available", "This game runtime does not provide typed queries.");

        var requiredCapability = capabilityOverride ?? (query switch
        {
            GetPlayerProfileQuery or GetServerDetailsQuery or GetServerDetailsByHostnameQuery => "network.inspect",
            GetNetworkOverviewQuery => "network.scan",
            GetSkillProgressQuery => "player.profile",
            GetBotnetStateQuery => "botnet.inspect",
            GetCloudServersQuery => "cloud.inspect",
            GetActivityConfigurationQuery or GetActivityStateQuery => "activities.manage",
            GetFactionStateQuery => "factions.inspect",
            GetAugmentationStateQuery => "augmentations.inspect",
            _ => throw new ScriptApiException("query-not-authorized", "This script query is not authorized.")
        });
        RequireCapability(requiredCapability);

        var result = await queries.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    internal async Task<TResult> SubmitAsync<TResult>(ICommand<TResult> command, string failureMessage)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await game.SubmitAsync(command, actor, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        return result.Status switch
        {
            CommandResultStatus.Succeeded when result.Value is not null => result.Value,
            CommandResultStatus.Rejected when result.Code == CommandResultCodes.OperationCanceled =>
                throw new OperationCanceledException(cancellationToken),
            CommandResultStatus.Rejected or CommandResultStatus.Failed =>
                throw new ScriptApiException(
                    result.Code ?? "unknown",
                    result.Message ?? failureMessage),
            _ => throw new InvalidOperationException("The command returned an unexpected result."),
        };
    }

    internal bool HasCapability(string capabilityId)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return game.Current.AvailableCapabilityIds.Contains(capabilityId, StringComparer.Ordinal);
    }

    internal void RequireCapability(string capabilityId)
    {
        if (!HasCapability(capabilityId))
        {
            throw new ScriptApiException(
                "capability-not-available",
                $"This action requires the '{capabilityId}' capability, which is not available yet.");
        }
    }

    internal IScriptLauncher RequireLauncher() =>
        launcher ?? throw new ScriptApiException(
            "script-launch-not-available",
            "Launching other scripts is not available in this session.");

    internal string? TargetOrNull(string? hostname)
    {
        if (!string.IsNullOrWhiteSpace(hostname))
            return hostname.Trim();
        return hostHostname;
    }

    internal int EffectiveThreads(int threads)
    {
        if (threads < 1)
            throw new ScriptApiException("invalid-threads", "Thread count must be at least 1.");
        return Math.Max(threads, processThreads);
    }

    private static ApiProcessInfo Map(CoreProcessInfo process) => new(
        process.Pid,
        process.Filename,
        process.Args,
        process.Threads,
        process.Hostname,
        process.State switch
        {
            NullByte.Core.Scripting.ScriptProcessState.Running => NullByte.ScriptApi.ScriptProcessState.Running,
            NullByte.Core.Scripting.ScriptProcessState.Completed => NullByte.ScriptApi.ScriptProcessState.Completed,
            NullByte.Core.Scripting.ScriptProcessState.Failed => NullByte.ScriptApi.ScriptProcessState.Failed,
            NullByte.Core.Scripting.ScriptProcessState.Killed => NullByte.ScriptApi.ScriptProcessState.Killed,
            _ => NullByte.ScriptApi.ScriptProcessState.Killed,
        },
        process.RamCost);
}
