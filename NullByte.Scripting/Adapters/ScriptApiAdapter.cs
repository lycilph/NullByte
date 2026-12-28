using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.ScriptApi;
using NullByte.Scripting.Runtime;

namespace NullByte.Scripting.Adapters;

/// <summary>
/// Maps the script-facing API onto Core commands and queries using the script's actor.
/// A launched process pins its host server (the default target), its launch thread count
/// (the minimum for timed server actions), its ancestor process ids and its Core-owned storage.
/// </summary>
internal sealed class ScriptApiAdapter : IScriptApi
{
    private readonly IGame game;
    private readonly Actor actor;
    private readonly Action<string> output;
    private readonly CancellationToken cancellationToken;
    private readonly OperationWaiter operationWaiter;
    private readonly IReadOnlyList<string> arguments;
    private readonly IDictionary<string, object?> storage;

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

    public ScriptApiAdapter(
        IGame game,
        Actor actor,
        Action<string> output,
        CancellationToken cancellationToken,
        OperationWaiter operationWaiter,
        ScriptRuntime? runtime = null,
        string? hostHostname = null,
        int processThreads = 1,
        IReadOnlyList<int>? ancestorPids = null,
        int? processId = null,
        IDictionary<string, object?>? storage = null,
        IReadOnlyList<string>? args = null,
        ServerId? hostServerId = null)
    {
        this.game = game ?? throw new ArgumentNullException(nameof(game));
        this.actor = actor;
        this.output = output ?? throw new ArgumentNullException(nameof(output));
        this.cancellationToken = cancellationToken;
        this.operationWaiter = operationWaiter ?? throw new ArgumentNullException(nameof(operationWaiter));
        Runtime = runtime;
        ProcessHostname = string.IsNullOrWhiteSpace(hostHostname) ? null : hostHostname.Trim();
        ProcessHostServerId = hostServerId;
        ProcessThreads = Math.Max(1, processThreads);
        AncestorPids = ancestorPids ?? [];
        ProcessId = processId;
        arguments = Array.AsReadOnly(args?.ToArray() ?? []);
        this.storage = storage ?? new ScriptStorageDictionary();
    }

    public IReadOnlyList<string> Args => arguments;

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

    public IDictionary<string, object?> Storage => storage;

    public void Print(object? value)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var line = value?.ToString() ?? string.Empty;
        try
        {
            output(line);
        }
        catch
        {
            // Output observer failures never fault a script.
        }
    }

    public async Task SleepAsync(TimeSpan duration)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (duration <= TimeSpan.Zero)
            throw new ScriptApiException("invalid-duration", "Sleep duration must be positive.");

        await RunOperationAsync(
            new SleepCommand(duration),
            static (_, _) => true).ConfigureAwait(false);
    }

    internal IGame Game => game;

    internal Actor Actor => actor;

    internal CancellationToken CancellationToken => cancellationToken;

    internal ScriptRuntime? Runtime { get; }

    internal string? ProcessHostname { get; }

    internal ServerId? ProcessHostServerId { get; }

    internal int ProcessThreads { get; }

    internal IReadOnlyList<int> AncestorPids { get; }

    internal int? ProcessId { get; }

    internal async Task<string?> ResolveTargetOrNullAsync(string? hostname)
    {
        if (!string.IsNullOrWhiteSpace(hostname))
            return hostname.Trim();
        if (ProcessHostServerId is null)
            return ProcessHostname;

        var details = await ResolveProcessHostAsync().ConfigureAwait(false);
        return details.Hostname;
    }

    internal async Task<string> ResolveDefaultHostnameAsync()
    {
        if (ProcessHostServerId is { } serverId)
        {
            var details = await ResolveProcessHostAsync().ConfigureAwait(false);
            return details.Hostname;
        }

        return ProcessHostname ?? game.Current.Player.CurrentServer;
    }

    internal int EffectiveThreads(int threads)
    {
        if (threads < 1)
            throw new ScriptApiException("invalid-threads", "Thread count must be at least 1.");
        return Math.Max(threads, ProcessThreads);
    }

    internal bool HasCapability(string unlockId)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var view = game.Current;
        return view.Mode == GameMode.Freeplay ||
               view.Unlocks.Unlocked.Contains(unlockId, StringComparer.Ordinal);
    }

    internal void RequireCapability(string unlockId)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (HasCapability(unlockId))
            return;

        throw new ScriptApiException(
            "unlock-required",
            $"This action requires the '{unlockId}' capability, which is not available yet.");
    }

    internal async Task<ServerDetailsQueryResult> ResolveServerAsync(string hostname, string? requiredCapability = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requiredCapability is not null)
            RequireCapability(requiredCapability);

        if (string.IsNullOrWhiteSpace(hostname) && ProcessHostServerId is not null)
            return await ResolveProcessHostAsync().ConfigureAwait(false);

        var target = string.IsNullOrWhiteSpace(hostname)
            ? ProcessHostname ?? game.Current.Player.CurrentServer
            : hostname.Trim();
        var details = await game
            .QueryAsync(new GetServerDetailsQuery(target), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return details ?? throw new ScriptApiException(
            "server-not-found",
            $"Server '{target}' does not exist or has not been discovered.");
    }

    private async Task<ServerDetailsQueryResult> ResolveProcessHostAsync()
    {
        cancellationToken.ThrowIfCancellationRequested();
        var serverId = ProcessHostServerId
            ?? throw new InvalidOperationException("This script has no pinned host server.");
        var details = await game
            .QueryAsync(new GetServerDetailsByIdQuery(serverId), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return details ?? throw new ScriptApiException(
            "server-not-found",
            "The server hosting this script is no longer available.");
    }

    internal async Task<TResult> QueryAsync<TResult>(
        IQuery<TResult> query,
        string? requiredCapability = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requiredCapability is not null)
            RequireCapability(requiredCapability);
        var result = await game.QueryAsync(query, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    internal async Task<TResult> RunOperationAsync<TStarted, TResult>(
        ICommand<TStarted> command,
        Func<TStarted, GameEvent, TResult> map)
        where TStarted : IOperationStart
    {
        cancellationToken.ThrowIfCancellationRequested();
        var outcome = await operationWaiter
            .WaitAsync(actor, command, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        return outcome switch
        {
            OperationWaitOutcome<TStarted>.Rejected rejected => throw new ScriptApiException(
                rejected.Code ?? "operation-rejected",
                rejected.Message ?? "Operation command was rejected."),
            OperationWaitOutcome<TStarted>.Canceled canceled => throw new OperationCanceledException(
                canceled.Event.OperationId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                cancellationToken),
            OperationWaitOutcome<TStarted>.Completed completed => map(completed.Started, completed.Event),
            _ => throw new InvalidOperationException("Unexpected operation outcome.")
        };
    }

    internal async Task<TResult> SendCommandAsync<TResult>(ICommand<TResult> command, string failureMessage)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await game.SendAsync(command, actor, cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.IsSuccess)
        {
            throw new ScriptApiException(
                result.RejectionCode ?? "command-rejected",
                result.Message ?? failureMessage);
        }

        return result.Value!;
    }
}
