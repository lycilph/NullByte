using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;
using NullByte.Scripting.Adapters;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Runtime;
using System.Collections.Immutable;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using CoreScriptProcessInfo = NullByte.Core.Gameplay.Scripting.ScriptProcessInfo;
using ScriptProcessState = NullByte.Core.Gameplay.Scripting.ScriptProcessState;

namespace NullByte.Scripting;

/// <summary>
/// Runtime service for player scripts. File-backed processes are authoritative in Core
/// (<see cref="StartScriptProcessCommand"/>/<see cref="CompleteScriptProcessCommand"/>);
/// this service coordinates compilation, execution, cancellation, owned-operation cleanup,
/// notifications and process-local API adapters without mutating Core state directly.
/// </summary>
public sealed class ScriptRuntime : IDisposable
{
    private readonly IGame game;
    private readonly IGameSession? session;
    private readonly OperationWaiter operationWaiter;
    private readonly ScriptCompilationCache compilations = new();
    private readonly Subject<ScriptNotification> notifications = new();
    private readonly IDisposable subscription;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Lock gate = new();
    private readonly Dictionary<int, ProcessHandle> handles = [];
    private readonly List<RestartOperation> restartOperations = [];
    private Task prestigeCleanup = Task.CompletedTask;
    private int restartEpoch;
    private int disposed;

    public ScriptRuntime(IGame game)
        : this(game ?? throw new ArgumentNullException(nameof(game)), null)
    {
    }

    public ScriptRuntime(IGameSession session)
        : this(session ?? throw new ArgumentNullException(nameof(session)), session)
    {
    }

    private ScriptRuntime(IGame game, IGameSession? session)
    {
        this.game = game;
        this.session = session;
        operationWaiter = new OperationWaiter(game);
        subscription = game.Events.Subscribe(OnGameEvent);
    }

    /// <summary>Runtime notifications for terminal/presentation wiring.</summary>
    public IObservable<ScriptNotification> Notifications => notifications.AsObservable();

    /// <summary>
    /// Starts a script stored on the named server as a file-backed Core process. Returns once the
    /// process has been created and started; execution continues in the background.
    /// </summary>
    public Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default) =>
        StartCoreAsync(
            Actor.Terminal,
            [],
            hostname,
            filename,
            args ?? throw new ArgumentNullException(nameof(args)),
            threads,
            Guid.Empty,
            persistedStorage: null,
            expectedGame: null,
            cancellationToken);

    internal async Task<int> StartChildProcessAsync(
        Actor actor,
        IGame launchGame,
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        IReadOnlyList<int> ancestorPids,
        CancellationToken cancellationToken)
    {
        var result = await StartCoreAsync(
            actor,
            ancestorPids,
            hostname,
            filename,
            args,
            threads,
            Guid.Empty,
            persistedStorage: null,
            expectedGame: launchGame,
            cancellationToken).ConfigureAwait(false);
        return result.Succeeded ? result.Pid : 0;
    }

    /// <summary>
    /// Ephemeral source-run path used by tests and tooling: compiles and executes supplied source
    /// without a VFS file, process record, RAM reservation or persisted storage.
    /// </summary>
    public async Task<ScriptRunResult> RunSourceAsync(
        string scriptId,
        string source,
        Action<string> output,
        CancellationToken cancellationToken = default,
        string hostname = "home",
        string filename = "script.cs",
        IReadOnlyList<string>? args = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptId);
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(output);

        if (cancellationToken.IsCancellationRequested)
            return CanceledSourceResult();

        return await Task.Run(
            () => RunSourceCoreAsync(
                scriptId, source, output, cancellationToken, hostname, filename, args),
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Measures the static per-thread RAM cost of a script file and its includes.</summary>
    public Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        CancellationToken cancellationToken = default) =>
        Task.Run(
            () => MeasureRamCoreAsync(hostname, filename, sourceText: null, cancellationToken),
            CancellationToken.None);

    /// <summary>Measures the static RAM cost using an in-memory primary source buffer.</summary>
    public Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        string sourceText,
        CancellationToken cancellationToken = default) =>
        Task.Run(
            () => MeasureRamCoreAsync(hostname, filename, sourceText, cancellationToken),
            CancellationToken.None);

    /// <summary>Static per-thread RAM cost of a file, or 0 when it cannot be measured.</summary>
    public async Task<double> GetScriptRamAsync(
        string filename,
        string hostname,
        CancellationToken cancellationToken = default)
    {
        var measured = await MeasureRamAsync(hostname, filename, cancellationToken).ConfigureAwait(false);
        return measured.Succeeded ? measured.RamCost : 0d;
    }

    /// <summary>Lists running script processes on the named host from this runtime's handles.</summary>
    public IReadOnlyList<NullByte.Core.Gameplay.Scripting.ScriptProcessInfo> ProcessesRunning(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return [];
        var trimmed = hostname.Trim();
        lock (gate)
        {
            return handles.Values
                .Where(handle => handle.State == ScriptProcessState.Running &&
                                 string.Equals(handle.Hostname, trimmed, StringComparison.OrdinalIgnoreCase))
                .OrderBy(handle => handle.Pid)
                .Select(handle => handle.ToInfo())
                .ToArray();
        }
    }

    /// <summary>Whether a normalized script file is running on the named host.</summary>
    public bool ScriptRunning(string filename, string hostname)
    {
        if (string.IsNullOrWhiteSpace(filename) || string.IsNullOrWhiteSpace(hostname))
            return false;
        if (!VirtualPath.TryNormalizeFile(filename, out var normalized, out _))
            return false;
        return ProcessesRunning(hostname)
            .Any(process => string.Equals(process.Filename, normalized, StringComparison.Ordinal));
    }

    /// <summary>RAM reserved by live processes on the named host.</summary>
    public double GetUsedRam(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return 0d;
        var trimmed = hostname.Trim();
        lock (gate)
        {
            return handles.Values
                .Where(handle => string.Equals(handle.Hostname, trimmed, StringComparison.OrdinalIgnoreCase))
                .Sum(handle => handle.RamCost);
        }
    }

    public double GetUsedRam(ServerId serverId)
    {
        lock (gate)
            return handles.Values.Where(handle => handle.HostServerId == serverId).Sum(handle => handle.RamCost);
    }

    public double GetUsedRam(Guid serverId)
    {
        lock (gate)
            return handles.Values.Where(handle => handle.HostServerId.Value == serverId).Sum(handle => handle.RamCost);
    }

    /// <summary>Requests cancellation of one running process through Core.</summary>
    public async Task<bool> KillAsync(int pid, CancellationToken cancellationToken = default)
    {
        var result = await game
            .SendAsync(new KillScriptProcessCommand(pid), Actor.Terminal, cancellationToken)
            .ConfigureAwait(false);
        return result.IsSuccess && result.Value;
    }

    /// <summary>Requests cancellation of every running process through Core.</summary>
    public async Task<int> KillAllAsync(CancellationToken cancellationToken = default)
    {
        var result = await game
            .SendAsync(new KillAllScriptProcessesCommand(), Actor.Terminal, cancellationToken)
            .ConfigureAwait(false);
        return result.IsSuccess ? result.Value : 0;
    }

    /// <summary>Synchronous convenience wrapper for terminal/legacy callers.</summary>
    public bool Kill(int pid) => KillAsync(pid).GetAwaiter().GetResult();

    /// <summary>Synchronous convenience wrapper for terminal/legacy callers.</summary>
    public int KillAll() => KillAllAsync().GetAwaiter().GetResult();

    /// <summary>
    /// Cancels all local script executions and waits for their cleanup (owned-operation
    /// cancellation and Core process completion) to finish before replacing a session.
    /// </summary>
    public async Task SuspendAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
            restartEpoch++;
        var restartTasks = CancelPendingRestarts();
        if (restartTasks.Length > 0)
            await Task.WhenAll(restartTasks).WaitAsync(cancellationToken).ConfigureAwait(false);

        while (true)
        {
            ProcessHandle[] snapshot;
            lock (gate)
            {
                snapshot = handles.Values.OrderBy(handle => handle.Pid).ToArray();
                foreach (var handle in snapshot)
                {
                    handle.MarkKilled();
                    handle.Cancellation.Cancel();
                }
            }

            if (snapshot.Length == 0)
                return;

            var tasks = snapshot
                .Select(handle => handle.Execution ?? Task.CompletedTask)
                .ToArray();
            await Task.WhenAll(tasks).WaitAsync(cancellationToken).ConfigureAwait(false);
            await Task.Yield();
        }
    }

    public Task CancelAllAndWaitAsync(CancellationToken cancellationToken = default) =>
        SuspendAsync(cancellationToken);

    /// <summary>
    /// Starts persisted launch records in the background against the active session, reporting
    /// each attempt once through <see cref="Notifications"/> (and <see cref="ProcessRestartAttempted"/>).
    /// </summary>
    public void BeginRestart(IReadOnlyList<PersistedScriptProcess> processes)
    {
        ArgumentNullException.ThrowIfNull(processes);
        if (processes.Count == 0 || Volatile.Read(ref disposed) != 0)
            return;

        var expectedGame = session?.Active ?? game;
        QueueRestart(expectedGame, processes.ToArray());
    }

    /// <summary>
    /// Claims pending persisted script restarts from the active game and begins attempting each
    /// record once against the active session. Records are only claimed after the new session is
    /// active; failures are reported through restart-attempt notifications.
    /// </summary>
    public async Task RestartPendingAsync(CancellationToken cancellationToken = default)
    {
        var epoch = 0;
        lock (gate)
        {
            if (Volatile.Read(ref disposed) != 0)
                return;
            epoch = restartEpoch;
        }

        var expectedGame = session?.Active ?? game;
        ImmutableArray<PersistedScriptProcess> pending;
        CommandResult<ImmutableArray<PersistedScriptProcess>> claimed;
        try
        {
            pending = await expectedGame
                .QueryAsync(new GetPendingScriptRestartsQuery(), cancellationToken)
                .ConfigureAwait(false);
            if (pending.IsDefaultOrEmpty || Volatile.Read(ref restartEpoch) != epoch)
                return;

            claimed = await expectedGame
                .SendAsync(new ClaimPendingScriptRestartsCommand(), Actor.System, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            return;
        }

        if (!claimed.IsSuccess || claimed.Value.IsDefaultOrEmpty)
            return;
        if (Volatile.Read(ref disposed) != 0 || Volatile.Read(ref restartEpoch) != epoch)
            return;
        if (session is not null && !ReferenceEquals(session.Active, expectedGame))
            return;

        QueueRestart(expectedGame, claimed.Value.ToArray(), epoch);
    }

    /// <summary>Raised once per persisted process after its restart attempt.</summary>
    public event Action<ScriptRestartOutcome>? ProcessRestartAttempted;

    /// <summary>Convenience event raised after a file-backed process starts, before code runs.</summary>
    public event Action<CoreScriptProcessInfo>? ProcessStarted;

    /// <summary>Convenience event raised when a file-backed process completes normally.</summary>
    public event Action<CoreScriptProcessInfo>? ProcessCompleted;

    /// <summary>Convenience event raised when a file-backed process fails.</summary>
    public event Action<CoreScriptProcessInfo, Exception>? ProcessFailed;

    /// <summary>Convenience event raised when a file-backed process is killed or canceled.</summary>
    public event Action<CoreScriptProcessInfo>? ProcessKilled;

    /// <summary>Convenience event raised after a process's execution and cleanup finish.</summary>
    public event Action<CoreScriptProcessInfo>? ProcessTerminated;

    /// <summary>Convenience event raised for each output line of a file-backed process.</summary>
    public event Action<int, string>? ProcessOutput;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        subscription.Dispose();
        lifetime.Cancel();
        _ = CancelPendingRestarts();

        ProcessHandle[] snapshot;
        lock (gate)
        {
            snapshot = handles.Values.ToArray();
            foreach (var handle in snapshot)
            {
                handle.MarkKilled();
                handle.Cancellation.Cancel();
            }
        }

        try
        {
            notifications.OnCompleted();
            notifications.Dispose();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task<ScriptStartResult> StartCoreAsync(
        Actor launchActor,
        IReadOnlyList<int> ancestorPids,
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        Guid storageId,
        ImmutableDictionary<string, PersistedScriptValue>? persistedStorage,
        IGame? expectedGame,
        CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(args);
        cancellationToken.ThrowIfCancellationRequested();

        var launchGame = expectedGame ?? session?.Active ?? game;
        try
        {
            return await Task.Run(
                () => StartCoreInnerAsync(
                    launchGame,
                    launchActor,
                    ancestorPids,
                    hostname,
                    filename,
                    args,
                    threads,
                    storageId,
                    persistedStorage,
                    cancellationToken),
                CancellationToken.None).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ObjectDisposedException)
        {
            return ScriptStartResult.Failure(
                "The active game changed while the script was being prepared.",
                rejectionCode: "game-changed");
        }
    }

    private async Task<ScriptStartResult> StartCoreInnerAsync(
        IGame launchGame,
        Actor launchActor,
        IReadOnlyList<int> ancestorPids,
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        Guid storageId,
        ImmutableDictionary<string, PersistedScriptValue>? persistedStorage,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cleanup = Volatile.Read(ref prestigeCleanup);
        if (!cleanup.IsCompleted)
            await cleanup.WaitAsync(cancellationToken).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(hostname))
            return ScriptStartResult.Failure("A target server hostname is required.");
        if (string.IsNullOrWhiteSpace(filename))
            return ScriptStartResult.Failure("A script filename is required.");
        if (threads < 1)
            return ScriptStartResult.Failure("Thread count must be at least 1.", rejectionCode: "invalid-threads");
        if (!VirtualPath.TryNormalizeFile(filename, out var normalized, out var pathError))
            return ScriptStartResult.Failure($"Invalid file name '{filename}': {pathError}");

        var details = await launchGame
            .QueryAsync(new GetServerDetailsQuery(hostname.Trim()), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (details is null)
        {
            return ScriptStartResult.Failure(
                $"Server '{hostname.Trim()}' does not exist or has not been discovered.",
                rejectionCode: "server-not-found");
        }

        if (!details.HasRootAccess)
        {
            return ScriptStartResult.Failure(
                $"You do not have root access on {details.Hostname}.",
                rejectionCode: "root-access-required");
        }

        var file = await launchGame
            .QueryAsync(new GetServerFileContentQuery(details.ServerId, normalized), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (file is null)
        {
            return ScriptStartResult.Failure(
                $"File not found: {normalized}",
                rejectionCode: "file-not-found");
        }

        async Task<string?> ReadIncludeAsync(string path)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var included = await launchGame
                .QueryAsync(new GetServerFileContentQuery(details.ServerId, path), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return included?.Content;
        }

        var compilation = await compilations
            .GetOrCompileAsync(file.Content, normalized, ReadIncludeAsync, cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!compilation.Succeeded)
        {
            return ScriptStartResult.Failure(
                $"Compilation failed for '{normalized}'.",
                compilation.Diagnostics);
        }

        var ramCost = compilation.RamCost * threads;
        if (!double.IsFinite(ramCost) || ramCost < 0d)
        {
            return ScriptStartResult.Failure(
                $"Invalid RAM cost calculated for '{normalized}'.",
                compilation.Diagnostics,
                "invalid-ram-cost");
        }

        if (session is not null && !ReferenceEquals(session.Active, launchGame))
        {
            return ScriptStartResult.Failure(
                "The active game changed while the script was being prepared.",
                rejectionCode: "game-changed");
        }

        var argsArray = args.ToImmutableArray();
        var ancestors = ancestorPids.ToImmutableArray();
        var start = await launchGame.SendAsync(
            new StartScriptProcessCommand(
                details.Hostname,
                normalized,
                argsArray,
                threads,
                ramCost,
                ancestors,
                storageId,
                persistedStorage),
            launchActor,
            cancellationToken).ConfigureAwait(false);
        if (!start.IsSuccess || start.Value <= 0)
        {
            return ScriptStartResult.Failure(
                start.Message ?? "The script could not be started.",
                rejectionCode: start.RejectionCode);
        }

        var pid = start.Value;
        var actor = ScriptActors.ForProcess(pid);
        var cancellation = new CancellationTokenSource();
        var handle = new ProcessHandle(
            pid,
            details.ServerId,
            details.Hostname,
            normalized,
            argsArray,
            threads,
            ramCost,
            ancestors,
            actor,
            cancellation);

        var shouldCancel = false;
        lock (gate)
        {
            if (Volatile.Read(ref disposed) != 0)
                shouldCancel = true;
            else
                handles.Add(pid, handle);
        }

        if (Volatile.Read(ref disposed) != 0)
        {
            cancellation.Cancel();
            await TryCompleteProcessAsync(launchGame, pid, ScriptProcessState.Killed).ConfigureAwait(false);
            cancellation.Dispose();
            return ScriptStartResult.Failure("The script runtime is shutting down.");
        }

        bool processActive;
        try
        {
            processActive = await IsCoreProcessRunningAsync(launchGame, pid).ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
            RemoveHandle(handle);
            cancellation.Dispose();
            return ScriptStartResult.Failure(
                "The active game changed while the script was being prepared.",
                rejectionCode: "game-changed");
        }

        if (cancellationToken.IsCancellationRequested || !processActive)
        {
            handle.MarkKilled();
            shouldCancel = true;
        }

        if (shouldCancel)
            cancellation.Cancel();

        var storage = new ProcessScriptStorage(launchGame, pid, actor, cancellation.Token);
        var api = new ScriptApiAdapter(
            launchGame,
            actor,
            line => PublishOutput(handle, line),
            cancellation.Token,
            operationWaiter,
            this,
            details.Hostname,
            threads,
            ancestors,
            pid,
            storage,
            argsArray,
            hostServerId: details.ServerId);

        PublishNotification(new ScriptStartedNotification(
            pid,
            details.Hostname,
            normalized,
            threads,
            ramCost,
            compilation.Diagnostics));
        Raise(ProcessStarted, handle.ToInfo());

        handle.Execution = RunProcessAsync(launchGame, handle, compilation, api);
        return ScriptStartResult.Success(pid, compilation.Diagnostics);
    }

    private async Task<ScriptRunResult> RunSourceCoreAsync(
        string scriptId,
        string source,
        Action<string> output,
        CancellationToken cancellationToken,
        string hostname,
        string filename,
        IReadOnlyList<string>? args)
    {
        if (cancellationToken.IsCancellationRequested)
            return CanceledSourceResult();

        var compilation = await compilations
            .GetOrCompileAsync(source, filename, readInclude: null, cancellationToken)
            .ConfigureAwait(false);
        if (!compilation.Succeeded)
        {
            return new ScriptRunResult(
                ScriptRunStatus.CompilationFailed,
                compilation.Diagnostics,
                "Script compilation failed.");
        }

        var launchGame = session?.Active ?? game;
        var started = await launchGame.SendAsync(
            new RecordScriptStartedCommand(hostname, filename),
            Actor.System,
            cancellationToken).ConfigureAwait(false);
        if (!started.IsSuccess)
        {
            return new ScriptRunResult(
                ScriptRunStatus.Failed,
                [],
                started.Message ?? "The script could not be started.");
        }

        var actor = Actor.Script(scriptId);
        var argsArray = args?.ToArray() ?? [];
        var storage = new ScriptStorageDictionary();
        var api = new ScriptApiAdapter(
            launchGame,
            actor,
            output,
            cancellationToken,
            operationWaiter,
            this,
            hostHostname: null,
            processThreads: 1,
            ancestorPids: [],
            processId: null,
            storage: storage,
            args: argsArray);
        try
        {
            await ScriptAssemblyLoader.RunAsync(
                compilation.Assembly,
                api,
                argsArray,
                cancellationToken).ConfigureAwait(false);
            return new ScriptRunResult(ScriptRunStatus.Succeeded, compilation.Diagnostics, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CancelOwnedOperationsAsync(launchGame, actor).ConfigureAwait(false);
            return CanceledSourceResult();
        }
        catch (ScriptApiException exception)
        {
            await CancelOwnedOperationsAsync(launchGame, actor).ConfigureAwait(false);
            return new ScriptRunResult(
                ScriptRunStatus.Failed,
                [],
                $"{exception.Code}: {exception.Message}");
        }
        catch (Exception exception)
        {
            await CancelOwnedOperationsAsync(launchGame, actor).ConfigureAwait(false);
            return new ScriptRunResult(ScriptRunStatus.Failed, [], exception.Message);
        }
    }

    private async Task<ScriptRamResult> MeasureRamCoreAsync(
        string hostname,
        string filename,
        string? sourceText,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(hostname))
            return ScriptRamResult.Failure("A target server hostname is required.");
        if (string.IsNullOrWhiteSpace(filename))
            return ScriptRamResult.Failure("A script filename is required.");
        if (!VirtualPath.TryNormalizeFile(filename, out var normalized, out var pathError))
            return ScriptRamResult.Failure($"Invalid file name '{filename}': {pathError}");

        var launchGame = session?.Active ?? game;
        var details = await launchGame
            .QueryAsync(new GetServerDetailsQuery(hostname.Trim()), cancellationToken)
            .ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (details is null)
        {
            return ScriptRamResult.Failure(
                $"Server '{hostname.Trim()}' does not exist or has not been discovered.");
        }

        string source;
        if (sourceText is null)
        {
            var file = await launchGame
                .QueryAsync(new GetServerFileContentQuery(details.ServerId, normalized), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (file is null)
                return ScriptRamResult.Failure($"File not found: {normalized}");
            source = file.Content;
        }
        else
        {
            source = sourceText;
        }

        async Task<string?> ReadIncludeAsync(string path)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var included = await launchGame
                .QueryAsync(new GetServerFileContentQuery(details.ServerId, path), cancellationToken)
                .ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return included?.Content;
        }

        var compilation = await compilations
            .GetOrCompileAsync(source, normalized, ReadIncludeAsync, cancellationToken)
            .ConfigureAwait(false);
        if (!compilation.Succeeded)
        {
            return ScriptRamResult.Failure(
                $"Compilation failed for '{normalized}'.",
                compilation.Diagnostics);
        }

        return ScriptRamResult.Success(
            compilation.RamCost,
            compilation.Diagnostics,
            compilation.RamBreakdown
                .Select(component => new ScriptRamComponent(component.Label, component.CostGb))
                .ToArray());
    }

    private async Task RunProcessAsync(
        IGame launchGame,
        ProcessHandle handle,
        ScriptCompilation compilation,
        ScriptApiAdapter api)
    {
        var token = handle.Cancellation.Token;
        var cancellationCleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = token.Register(
            () => _ = CancelOwnedOperationsAndSignalAsync(launchGame, handle.Actor, cancellationCleanup));

        var terminalState = ScriptProcessState.Completed;
        Exception? failure = null;
        try
        {
            await ScriptAssemblyLoader.RunAsync(
                compilation.Assembly,
                api,
                handle.ArgList,
                token).ConfigureAwait(false);
            if (token.IsCancellationRequested)
                terminalState = ScriptProcessState.Killed;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            terminalState = ScriptProcessState.Killed;
        }
        catch (Exception exception)
        {
            terminalState = ScriptProcessState.Failed;
            failure = exception;
        }

        if (token.IsCancellationRequested)
        {
            terminalState = ScriptProcessState.Killed;
            failure = null;
        }

        try
        {
            if (!token.IsCancellationRequested)
                handle.Cancellation.Cancel();
            await cancellationCleanup.Task.ConfigureAwait(false);
        }
        catch
        {
            // Cleanup is best effort; complete the process below so RAM can be released.
        }

        var finalState = terminalState;
        var completed = await TryCompleteProcessAsync(launchGame, handle.Pid, terminalState).ConfigureAwait(false);
        if (completed is not null)
            finalState = completed.State;

        handle.SetFinalState(finalState);
        RemoveHandle(handle);
        var info = handle.ToInfo();
        if (finalState == ScriptProcessState.Killed)
        {
            PublishNotification(new ScriptCanceledNotification(
                handle.Pid,
                handle.Hostname,
                handle.Filename));
            Raise(ProcessKilled, info);
        }
        else if (finalState == ScriptProcessState.Failed)
        {
            var error = FormatFailure(failure);
            PublishNotification(new ScriptFailedNotification(
                handle.Pid,
                handle.Hostname,
                handle.Filename,
                error));
            Raise(ProcessFailed, info, failure ?? new InvalidOperationException(error));
        }
        else if (finalState == ScriptProcessState.Completed)
        {
            Raise(ProcessCompleted, info);
        }

        Raise(ProcessTerminated, info);
    }

    private async Task<CoreScriptProcessInfo?> TryCompleteProcessAsync(
        IGame launchGame,
        int pid,
        ScriptProcessState outcome)
    {
        try
        {
            var result = await launchGame
                .SendAsync(
                    new CompleteScriptProcessCommand(pid, outcome),
                    Actor.System,
                    CancellationToken.None)
                .ConfigureAwait(false);
            return result.IsSuccess ? result.Value : null;
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string FormatFailure(Exception? failure) => failure switch
    {
        null => "Unknown script failure.",
        ScriptApiException apiException => $"{apiException.Code}: {apiException.Message}",
        _ => failure.Message
    };

    private static async Task<bool> IsCoreProcessRunningAsync(IGame game, int pid)
    {
        var process = await game
            .QueryAsync(new GetScriptProcessQuery(pid), CancellationToken.None)
            .ConfigureAwait(false);
        return process is { State: ScriptProcessState.Running };
    }

    private static async Task CancelOwnedOperationsAndSignalAsync(
        IGame launchGame,
        Actor actor,
        TaskCompletionSource completion)
    {
        try
        {
            await CancelOwnedOperationsAsync(launchGame, actor).ConfigureAwait(false);
        }
        finally
        {
            completion.TrySetResult();
        }
    }

    private static async Task CancelOwnedOperationsAsync(IGame launchGame, Actor actor)
    {
        try
        {
            await launchGame
                .SendAsync(new CancelOwnedOperationsCommand(), actor, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void QueueRestart(IGame expectedGame, PersistedScriptProcess[] records, int? expectedEpoch = null)
    {
        if (records.Length == 0)
            return;

        var operation = new RestartOperation(CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token));
        lock (gate)
        {
            if (Volatile.Read(ref disposed) != 0 ||
                (expectedEpoch is not null && expectedEpoch.Value != restartEpoch))
            {
                operation.Cancellation.Dispose();
                return;
            }

            restartOperations.Add(operation);
            operation.Task = Task.Run(() => RunRestartAsync(expectedGame, records, operation));
        }
    }

    private async Task RunRestartAsync(
        IGame expectedGame,
        PersistedScriptProcess[] records,
        RestartOperation operation)
    {
        try
        {
            await RestartAsync(expectedGame, records, operation.Cancellation.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (operation.Cancellation.IsCancellationRequested)
        {
        }
        finally
        {
            lock (gate)
                restartOperations.Remove(operation);
            operation.Cancellation.Dispose();
        }
    }

    private Task[] CancelPendingRestarts()
    {
        RestartOperation[] operations;
        lock (gate)
            operations = [.. restartOperations];

        foreach (var operation in operations)
        {
            try
            {
                operation.Cancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        return [.. operations.Select(operation => operation.Task)];
    }

    private async Task RestartAsync(
        IGame expectedGame,
        PersistedScriptProcess[] records,
        CancellationToken token)
    {
        foreach (var record in records)
        {
            if (Volatile.Read(ref disposed) != 0 || token.IsCancellationRequested)
                return;
            if (session is not null && !ReferenceEquals(session.Active, expectedGame))
                return;

            string? hostname = null;
            ScriptRestartOutcome outcome;
            try
            {
                var overview = await expectedGame
                    .QueryAsync(new GetNetworkOverviewQuery(), token)
                    .ConfigureAwait(false);
                var host = overview.Servers.FirstOrDefault(server => server.ServerId == record.HostServerId);
                if (host is null)
                {
                    outcome = new ScriptRestartOutcome(
                        record,
                        null,
                        ScriptStartResult.Failure(
                            "The host server no longer exists or has not been discovered."));
                }
                else
                {
                    hostname = host.Hostname;
                    var result = await StartCoreAsync(
                        Actor.System,
                        [],
                        host.Hostname,
                        record.Filename,
                        record.Args,
                        record.Threads,
                        record.StorageId,
                        record.Storage,
                        expectedGame,
                        token).ConfigureAwait(false);
                    outcome = new ScriptRestartOutcome(record, hostname, result);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                outcome = new ScriptRestartOutcome(
                    record,
                    hostname,
                    ScriptStartResult.Failure(exception.Message));
            }

            NotifyRestartAttempted(outcome);
        }
    }

    private void NotifyRestartAttempted(ScriptRestartOutcome outcome)
    {
        PublishNotification(new ScriptRestartAttemptedNotification(outcome));
        var handlers = ProcessRestartAttempted;
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<ScriptRestartOutcome>)handler)(outcome);
            }
            catch
            {
                // Observer failures never fault the runtime or other observers.
            }
        }
    }

    private void OnGameEvent(GameEvent gameEvent)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;
        switch (gameEvent)
        {
            case ScriptKillRequested killed:
                foreach (var pid in killed.Pids)
                    RequestKill(pid);
                break;
            case CloudServerRenamed renamed:
                UpdateHandleHostname(renamed.ServerId, renamed.Hostname);
                break;
            case PrestigeCompleted prestige:
                {
                    lock (gate)
                        restartEpoch++;
                    var restartTasks = CancelPendingRestarts();
                    var handlesCleanup = CancelPrestigeHandles(prestige.ScriptNextPid);
                    Volatile.Write(
                        ref prestigeCleanup,
                        AwaitCleanupAsync([.. restartTasks, handlesCleanup]));
                    break;
                }
        }
    }

    private void RequestKill(int pid)
    {
        ProcessHandle? handle;
        lock (gate)
        {
            if (!handles.TryGetValue(pid, out handle))
                return;

            handle.MarkKilled();
        }

        try
        {
            handle.Cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void UpdateHandleHostname(ServerId serverId, string hostname)
    {
        lock (gate)
        {
            foreach (var handle in handles.Values)
            {
                if (handle.HostServerId == serverId)
                    handle.UpdateHostname(hostname);
            }
        }
    }

    private Task CancelPrestigeHandles(int scriptNextPid)
    {
        ProcessHandle[] snapshot;
        lock (gate)
        {
            snapshot = handles.Values
                .Where(handle => scriptNextPid <= 0 || handle.Pid < scriptNextPid)
                .OrderBy(handle => handle.Pid)
                .ToArray();
            foreach (var handle in snapshot)
            {
                handle.MarkKilled();
                handle.Cancellation.Cancel();
            }
        }

        return snapshot.Length == 0
            ? Task.CompletedTask
            : Task.WhenAll(snapshot.Select(handle => handle.Execution ?? Task.CompletedTask));
    }

    private void RemoveHandle(ProcessHandle handle)
    {
        lock (gate)
        {
            if (handles.TryGetValue(handle.Pid, out var current) &&
                ReferenceEquals(current, handle))
            {
                handles.Remove(handle.Pid);
            }
        }
    }

    private void PublishOutput(ProcessHandle handle, string line)
    {
        if (handle.Cancellation.IsCancellationRequested)
            return;
        PublishNotification(new ScriptOutputNotification(handle.Pid, handle.Filename, line));
        var handlers = ProcessOutput;
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<int, string>)handler)(handle.Pid, line);
            }
            catch
            {
                // Output listener failures never fault a script.
            }
        }
    }

    private static void Raise(Action<CoreScriptProcessInfo>? handlers, CoreScriptProcessInfo info)
    {
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<CoreScriptProcessInfo>)handler)(info);
            }
            catch
            {
                // Observer failures never fault the runtime or other observers.
            }
        }
    }

    private static void Raise(
        Action<CoreScriptProcessInfo, Exception>? handlers,
        CoreScriptProcessInfo info,
        Exception failure)
    {
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<CoreScriptProcessInfo, Exception>)handler)(info, failure);
            }
            catch
            {
                // Observer failures never fault the runtime or other observers.
            }
        }
    }

    private void PublishNotification(ScriptNotification notification)
    {
        try
        {
            notifications.OnNext(notification);
        }
        catch
        {
            // Listener failures never fault a script or the runtime.
        }
    }

    private static ScriptRunResult CanceledSourceResult() =>
        new(ScriptRunStatus.Canceled, [], "Script canceled.");

    private static async Task AwaitCleanupAsync(params Task[] tasks)
    {
        try
        {
            await Task.WhenAll(tasks).ConfigureAwait(false);
        }
        catch
        {
            // Cleanup is best effort; later operations observe the canceled state or disposal.
        }
    }

    private sealed class RestartOperation(CancellationTokenSource cancellation)
    {
        public CancellationTokenSource Cancellation { get; } = cancellation;

        public Task Task { get; set; } = Task.CompletedTask;
    }

    private sealed class ProcessHandle(
        int pid,
        ServerId hostServerId,
        string hostHostname,
        string filename,
        ImmutableArray<string> args,
        int threads,
        double ramCost,
        ImmutableArray<int> ancestorPids,
        Actor actor,
        CancellationTokenSource cancellation)
    {
        private int state = (int)ScriptProcessState.Running;
        private string hostname = hostHostname;

        public int Pid { get; } = pid;

        public ServerId HostServerId { get; } = hostServerId;

        public string Hostname => Volatile.Read(ref hostname);

        public string Filename { get; } = filename;

        public ImmutableArray<string> Args { get; } = args;

        public IReadOnlyList<string> ArgList { get; } = args.IsDefaultOrEmpty ? [] : args.ToArray();

        public int Threads { get; } = threads;

        public double RamCost { get; } = ramCost;

        public ImmutableArray<int> AncestorPids { get; } = ancestorPids;

        public Actor Actor { get; } = actor;

        public CancellationTokenSource Cancellation { get; } = cancellation;

        public Task? Execution { get; set; }

        public ScriptProcessState State => (ScriptProcessState)Volatile.Read(ref state);

        public void UpdateHostname(string value) => Volatile.Write(ref hostname, value);

        public void MarkKilled() => Volatile.Write(ref state, (int)ScriptProcessState.Killed);

        public void SetFinalState(ScriptProcessState finalState) =>
            Volatile.Write(ref state, (int)finalState);

        public NullByte.Core.Gameplay.Scripting.ScriptProcessInfo ToInfo() => new(
            Pid,
            Filename,
            Args,
            Threads,
            HostServerId,
            Hostname,
            State,
            RamCost,
            AncestorPids);
    }
}
