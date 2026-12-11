using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ScriptApi;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Runtime;

namespace NullByte.Scripting;

/// <summary>
/// Coordinates script compilation, actor identity, execution and script-owned cancellation.
/// </summary>
public sealed class ScriptHost : IScriptHost
{
    private readonly IGameSession session;
    private readonly ScriptCompiler compiler = new();
    private readonly ScriptRunner runner = new();

    public ScriptHost(IGame game)
        : this(new GameSession(game))
    {
    }

    public ScriptHost(IGameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
    }

    public async Task RunAsync(string source, Action<string> output, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);
        cancellationToken.ThrowIfCancellationRequested();

        var compilation = await Task.Run(
            () => compiler.Compile(source),
            cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (!compilation.Succeeded)
            throw new ScriptCompilationException(compilation.Diagnostics);

        var game = session.Current;
        var actor = new Actor(ActorKind.Script, Guid.NewGuid().ToString("D"));
        var cancellationCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationRegistration = cancellationToken.Register(
            () => _ = CancelOwnedOperationsAndCompleteAsync(game, actor, cancellationCompletion));

        var api = new ScriptApiAdapter(
            game,
            game as IGameQueries,
            actor,
            cancellationToken,
            output);

        try
        {
            await runner.RunAsync(compilation, api, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // A script's lifetime bounds the lifetime of its operations: whatever it left running,
            // whether it was never awaited or the script failed, is canceled when the script ends.
            if (cancellationToken.IsCancellationRequested)
                await cancellationCompletion.Task.ConfigureAwait(false);
            else
                await CancelOwnedOperationsAsync(game, actor).ConfigureAwait(false);
        }
    }

    private async Task CancelOwnedOperationsAndCompleteAsync(
        IGame game,
        Actor actor,
        TaskCompletionSource completion)
    {
        try
        {
            await CancelOwnedOperationsAsync(game, actor).ConfigureAwait(false);
            completion.TrySetResult();
        }
        catch (Exception exception)
        {
            completion.TrySetException(exception);
        }
    }

    private async Task CancelOwnedOperationsAsync(IGame game, Actor actor)
    {
        try
        {
            await game.SubmitAsync(
                new CancelOwnedOperationsCommand(),
                actor,
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            // The game is already shutting down; there is no live operation to cancel.
        }
        catch (InvalidOperationException exception)
        {
            System.Diagnostics.Trace.TraceWarning("Could not cancel operations for a stopping script: {0}", exception.Message);
        }
    }

    /// <summary>
    /// Adapts <see cref="IScriptApi"/> calls to typed Core commands and queries on
    /// the game pinned at run start, as <c>Actor.Script(id)</c>.
    /// </summary>
    private sealed class ScriptApiAdapter(
        IGame game,
        IGameQueries? queries,
        Actor actor,
        CancellationToken cancellationToken,
        Action<string> print) : IScriptApi
    {
        public void Print(string message)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(message);
            print(message);
        }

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
                new HackCommand(TargetOrNull(hostname), ValidateThreads(threads)),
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
                new GrowCommand(TargetOrNull(hostname), ValidateThreads(threads)),
                "The grow command could not be completed.").ConfigureAwait(false);
            return new ScriptGrowResult(
                result.MoneyGrown,
                result.SecurityAfter,
                result.TargetHostname);
        }

        public async Task<ScriptWeakenResult> WeakenAsync(string hostname = "", int threads = 1)
        {
            var result = await SubmitAsync(
                new WeakenCommand(TargetOrNull(hostname), ValidateThreads(threads)),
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

        public async Task<IReadOnlyList<string>> ScanAsync(string hostname = "")
        {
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

        // Script RAM allocation tracking arrives with the process model (Slice 2);
        // until then no script RAM is reserved anywhere, so used RAM is 0.
        public async Task<double> GetServerUsedRamAsync(string hostname = "")
        {
            await ResolveServerAsync(hostname).ConfigureAwait(false);
            return 0d;
        }

        public async Task<bool> HasRootAccessAsync(string hostname = "") =>
            (await ResolveServerAsync(hostname).ConfigureAwait(false)).HasRootAccess;

        private async Task<ServerDetailsView> ResolveServerAsync(string hostname)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(hostname))
            {
                var profile = await QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);
                if (profile.CurrentServerId is not { } currentServerId)
                    throw new ScriptApiException("not-connected", "You are not connected to a server.");

                var current = await QueryAsync(new GetServerDetailsQuery(currentServerId)).ConfigureAwait(false);
                return current
                    ?? throw new ScriptApiException("server-not-found", "The current server could not be found.");
            }

            var details = await QueryAsync(new GetServerDetailsByHostnameQuery(hostname)).ConfigureAwait(false);
            return details
                ?? throw new ScriptApiException(
                    "server-not-found",
                    $"Server '{hostname.Trim()}' does not exist or has not been discovered.");
        }

        private async Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (queries is null)
                throw new ScriptApiException("query-not-available", "This game runtime does not provide typed queries.");

            var result = await queries.QueryAsync(query, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return result;
        }

        private async Task<TResult> SubmitAsync<TResult>(ICommand<TResult> command, string failureMessage)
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

        private static string? TargetOrNull(string? hostname) =>
            string.IsNullOrWhiteSpace(hostname) ? null : hostname.Trim();

        private static int ValidateThreads(int threads) =>
            threads >= 1
                ? threads
                : throw new ScriptApiException("invalid-threads", "Thread count must be at least 1.");
    }
}
