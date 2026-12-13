using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Scripting.Adapters;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting.Runtime;

/// <summary>
/// Launches and manages player script processes started from files in the
/// virtual file system. Each process runs on a host server (root access is
/// required there), reserves its static RAM cost × threads against that
/// server for its lifetime, and executes against the game pinned at launch
/// as <c>Actor.Script("process-&lt;pid&gt;")</c>. Processes live in memory:
/// replacing the game session cancels them all. Saves keep only a launch
/// record per running process (see <see cref="IScriptProcessPersistence"/>);
/// loading a save starts those scripts anew, so no state of a script is ever
/// persisted.
/// </summary>
public sealed class ScriptService : IScriptLauncher, IScriptProcessPersistence, IDisposable
{
    /// <summary>
    /// How long a restart waits for the previous session's processes to finish unwinding. They
    /// can still hold RAM reservations on servers that share an identity with the restored game.
    /// </summary>
    private static readonly TimeSpan UnwindTimeout = TimeSpan.FromSeconds(5);

    private readonly IGameSession session;
    private readonly ScriptCompiler compiler = new();
    private readonly ScriptRunner runner = new();
    private readonly ScriptProcessManager processManager = new();
    private readonly SemaphoreSlim startLock = new(1, 1);
    private readonly object sessionGate = new();
    private readonly CancellationTokenSource lifetime = new();
    private int disposed;

    public ScriptService(IGameSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        this.session = session;
        session.Changed += OnSessionChanged;
    }

    public event Action<ScriptProcessInfo>? ProcessStarted;
    public event Action<ScriptProcessInfo>? ProcessCompleted;
    public event Action<ScriptProcessInfo, Exception>? ProcessFailed;
    public event Action<ScriptProcessInfo>? ProcessTerminated;
    public event Action<int, string>? ProcessOutput;
    public event Action<ScriptRestartOutcome>? ProcessRestartAttempted;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        session.Changed -= OnSessionChanged;
        // Stops a restart that is still working through its records. Like the semaphore below,
        // the source is managed-only and is reclaimed with the service.
        lifetime.Cancel();
        lock (sessionGate)
            processManager.KillAll();
        // An in-flight StartAsync may still need to release this semaphore.
        // It is managed-only and will be reclaimed with the service.
    }

    public Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default) =>
        StartCoreAsync(hostname, filename, args, threads, [], cancellationToken);

    // ancestorPids: PIDs of the scripts that launched the new process (empty for player launches).
    private async Task<ScriptStartResult> StartCoreAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        IReadOnlyList<int> ancestorPids,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (string.IsNullOrWhiteSpace(hostname))
            return ScriptStartResult.Failure("A target server hostname is required.");
        if (string.IsNullOrWhiteSpace(filename))
            return ScriptStartResult.Failure("A script filename is required.");
        if (threads < 1)
            return ScriptStartResult.Failure("Thread count must be at least 1.");

        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        await startLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
            processManager.RemoveCompleted();

            var loaded = await LoadAndCompileAsync(hostname, filename, cancellationToken).ConfigureAwait(false);
            if (loaded.Failure is not null)
                return loaded.Failure;

            var (game, queries, details, compilation) = loaded.Resolve();
            if (!details.HasRootAccess)
                return ScriptStartResult.Failure($"You do not have root access on {details.Hostname}.");

            var normalized = loaded.NormalizedFilename!;
            var ramCost = compilation.RamCost * threads;
            if (!double.IsFinite(ramCost) || ramCost < 0)
                return ScriptStartResult.Failure($"Invalid RAM cost calculated for '{normalized}'.");

            var available = details.RamGb - GetUsedRam(details.Id);
            if (ramCost > available)
            {
                return ScriptStartResult.Failure(
                    $"Not enough RAM on {details.Hostname}. " +
                    $"Required: {ramCost:F2} GB. Available: {Math.Max(0, available):F2} GB.");
            }

            ScriptProcess process;
            ScriptApiAdapter api;
            Actor actor;
            lock (sessionGate)
            {
                if (Volatile.Read(ref disposed) != 0)
                    return ScriptStartResult.Failure("The script service is shutting down.");
                if (!ReferenceEquals(game, session.Current))
                    return ScriptStartResult.Failure("The active game changed while the script was being prepared.");

                process = processManager.Create(
                    normalized, details.Id, details.Hostname, args, threads, ramCost, ancestorPids);
                actor = new Actor(ActorKind.Script, $"process-{process.Pid}");
                api = new ScriptApiAdapter(
                    game,
                    queries,
                    actor,
                    process.Cancellation.Token,
                    line => PublishOutput(process.Pid, line),
                    hostHostname: details.Hostname,
                    processThreads: threads,
                    launcher: new ChildLauncher(this, ancestorPids.Append(process.Pid).ToArray()));
            }

            NotifyStarted(process);
            process.Execution = RunAndObserveAsync(process, compilation, api, game, actor);
            _ = NotifyTerminatedWhenExecutionCompletesAsync(process);
            return ScriptStartResult.Success(process.Pid);
        }
        finally
        {
            startLock.Release();
        }
    }

    public async Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return ScriptRamResult.Failure("A target server hostname is required.");
        if (string.IsNullOrWhiteSpace(filename))
            return ScriptRamResult.Failure("A script filename is required.");

        var loaded = await LoadForMeasurementAsync(hostname, filename, cancellationToken).ConfigureAwait(false);
        return loaded;
    }

    public async Task<ScriptRamResult> MeasureRamForSourceAsync(
        string? hostname,
        string filename,
        string source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (string.IsNullOrWhiteSpace(filename))
            return ScriptRamResult.Failure("A script filename is required.");
        if (!ScriptPath.TryNormalizeFile(filename, out var normalized, out var pathError))
            return ScriptRamResult.Failure($"Invalid file name '{filename}': {pathError}");

        var game = session.Current;
        if (game is not IGameQueries queries)
            return ScriptRamResult.Failure("The active game runtime does not provide typed queries.");

        ServerDetailsView? details = null;
        if (!string.IsNullOrWhiteSpace(hostname))
        {
            cancellationToken.ThrowIfCancellationRequested();
            details = await queries.QueryAsync(new GetServerDetailsByHostnameQuery(hostname.Trim()), cancellationToken)
                .ConfigureAwait(false);
            if (details is null)
                return ScriptRamResult.Failure($"Unknown server: {hostname}");
        }

        var compilation = await CompileForMeasurementAsync(queries, details, normalized, source, cancellationToken)
            .ConfigureAwait(false);
        return ToRamResult(normalized, compilation);
    }

    private async Task<ScriptRamResult> LoadForMeasurementAsync(
        string hostname,
        string filename,
        CancellationToken cancellationToken)
    {
        if (!ScriptPath.TryNormalizeFile(filename, out var normalized, out var pathError))
            return ScriptRamResult.Failure($"Invalid file name '{filename}': {pathError}");

        var game = session.Current;
        if (game is not IGameQueries queries)
            return ScriptRamResult.Failure("The active game runtime does not provide typed queries.");

        cancellationToken.ThrowIfCancellationRequested();
        var details = await queries.QueryAsync(new GetServerDetailsByHostnameQuery(hostname), cancellationToken)
            .ConfigureAwait(false);
        if (details is null)
            return ScriptRamResult.Failure($"Unknown server: {hostname}");

        cancellationToken.ThrowIfCancellationRequested();
        var file = await queries.QueryAsync(new GetFileContentQuery(details.Id, normalized), cancellationToken)
            .ConfigureAwait(false);
        if (file is null)
            return ScriptRamResult.Failure($"File not found: {normalized}");

        var compilation = await CompileForMeasurementAsync(queries, details, normalized, file.Content, cancellationToken)
            .ConfigureAwait(false);
        return ToRamResult(normalized, compilation);
    }

    private async Task<ScriptCompilation> CompileForMeasurementAsync(
        IGameQueries queries,
        ServerDetailsView? details,
        string normalized,
        string source,
        CancellationToken cancellationToken)
    {
        async Task<string?> ReadIncludeAsync(string path)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (details is null)
                return null;
            var included = await queries.QueryAsync(new GetFileContentQuery(details.Id, path), cancellationToken)
                .ConfigureAwait(false);
            return included?.Content;
        }

        return await Task.Run(
            () => compiler.CompileAsync(source, normalized, ReadIncludeAsync, cancellationToken),
            cancellationToken).ConfigureAwait(false);
    }

    private static ScriptRamResult ToRamResult(string normalized, ScriptCompilation compilation) =>
        compilation.Succeeded
            ? ScriptRamResult.Success(compilation.RamCost, compilation.Breakdown)
            : ScriptRamResult.Failure(
                $"Compilation failed for '{normalized}'.",
                compilation.Diagnostics.Select(diagnostic => diagnostic.ToString()).ToArray(),
                ToSourceDiagnostics(compilation.Diagnostics));

    private static IReadOnlyList<ScriptRamDiagnostic> ToSourceDiagnostics(IEnumerable<ScriptDiagnostic> diagnostics) =>
        diagnostics.Select(diagnostic => new ScriptRamDiagnostic(
            diagnostic.Id,
            diagnostic.Message,
            diagnostic.Severity == ScriptDiagnosticSeverity.Error
                ? ScriptRamDiagnosticSeverity.Error
                : ScriptRamDiagnosticSeverity.Warning,
            diagnostic.File,
            diagnostic.Line,
            diagnostic.Column)).ToArray();

    public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) =>
        string.IsNullOrWhiteSpace(hostname)
            ? []
            : processManager.RunningForHostname(hostname.Trim()).Select(process => process.Info).ToArray();

    public bool Kill(int pid) => processManager.Kill(pid);

    public int KillAll() => processManager.KillAll();

    public bool ScriptRunning(string filename, string hostname)
    {
        if (string.IsNullOrWhiteSpace(filename) || string.IsNullOrWhiteSpace(hostname))
            return false;
        if (!ScriptPath.TryNormalizeFile(filename, out var normalized, out _))
            return false;

        return processManager.RunningForHostname(hostname.Trim())
            .Any(process => string.Equals(process.Filename, normalized, StringComparison.Ordinal));
    }

    public async Task<double> GetScriptRamAsync(
        string filename,
        string hostname,
        CancellationToken cancellationToken = default)
    {
        var measured = await MeasureRamAsync(hostname, filename, cancellationToken).ConfigureAwait(false);
        return measured.Succeeded ? measured.RamCost : 0d;
    }

    public double GetUsedRam(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return 0;
        return processManager.RunningForHostname(hostname.Trim()).Sum(process => process.RamCost);
    }

    public double GetUsedRam(Guid hostServerId) =>
        processManager.RunningForHost(hostServerId).Sum(process => process.RamCost);

    public IReadOnlyList<PersistedScriptProcess> CaptureProcesses() =>
        processManager.PersistableProcesses()
            .Select(process => new PersistedScriptProcess(
                process.HostServerId, process.Filename, process.Args.ToArray(), process.Threads))
            .ToArray();

    public void BeginRestart(IReadOnlyList<PersistedScriptProcess> processes)
    {
        ArgumentNullException.ThrowIfNull(processes);
        if (processes.Count == 0 || Volatile.Read(ref disposed) != 0)
            return;

        // Taken before returning: the caller has just committed the session these records belong to,
        // and any process of the replaced session has already been told to stop.
        var game = session.Current;
        var unwinding = processManager.PendingExecutions();
        var records = processes.ToArray();
        _ = Task.Run(() => RestartAsync(game, records, unwinding));
    }

    private async Task RestartAsync(IGame game, PersistedScriptProcess[] records, Task[] unwinding)
    {
        var token = lifetime.Token;
        try
        {
            // The restored game can contain the same servers as the replaced one, so wait until
            // the previous processes have released their RAM instead of counting it against the restart.
            if (unwinding.Length > 0)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                await Task.WhenAny(Task.WhenAll(unwinding), Task.Delay(UnwindTimeout, timeout.Token))
                    .ConfigureAwait(false);
                timeout.Cancel();
            }

            foreach (var record in records)
            {
                token.ThrowIfCancellationRequested();
                if (!ReferenceEquals(session.Current, game))
                    return; // Replaced again: the remaining records belong to a session that is gone.

                var outcome = await RestartOneAsync(game, record, token).ConfigureAwait(false);
                NotifyRestartAttempted(outcome);
            }
        }
        catch (OperationCanceledException)
        {
            // The service was disposed while restarting.
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Restarting the saved script processes failed: {0}", exception);
        }
    }

    private async Task<ScriptRestartOutcome> RestartOneAsync(
        IGame game,
        PersistedScriptProcess record,
        CancellationToken cancellationToken)
    {
        string? hostname = null;
        try
        {
            if (game is not IGameQueries queries)
                return Restart(record, hostname, "The active game runtime does not provide typed queries.");

            var details = await queries.QueryAsync(new GetServerDetailsQuery(record.HostServerId), cancellationToken)
                .ConfigureAwait(false);
            if (details is null)
                return Restart(record, hostname, "The host server no longer exists or has not been discovered.");

            hostname = details.Hostname;
            var result = await StartCoreAsync(
                details.Hostname, record.Filename, record.Args, record.Threads, [], cancellationToken)
                .ConfigureAwait(false);
            return new ScriptRestartOutcome(record, hostname, result);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Restart(record, hostname, exception.Message);
        }

        static ScriptRestartOutcome Restart(PersistedScriptProcess process, string? host, string failure) =>
            new(process, host, ScriptStartResult.Failure(failure));
    }

    private void NotifyRestartAttempted(ScriptRestartOutcome outcome)
    {
        var handlers = ProcessRestartAttempted;
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<ScriptRestartOutcome>)handler)(outcome);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError(
                    "A ProcessRestartAttempted observer threw for '{0}': {1}", outcome.Process.Filename, exception);
            }
        }
    }

    private void OnSessionChanged(IGame game)
    {
        lock (sessionGate)
            processManager.KillAll();
    }

    private async Task<LoadedScript> LoadAndCompileAsync(
        string hostname,
        string filename,
        CancellationToken cancellationToken)
    {
        if (!ScriptPath.TryNormalizeFile(filename, out var normalized, out var pathError))
            return LoadedScript.Fail(ScriptStartResult.Failure($"Invalid file name '{filename}': {pathError}"));

        var game = session.Current;
        if (game is not IGameQueries queries)
            return LoadedScript.Fail(ScriptStartResult.Failure("The active game runtime does not provide typed queries."));

        cancellationToken.ThrowIfCancellationRequested();
        var details = await queries.QueryAsync(new GetServerDetailsByHostnameQuery(hostname), cancellationToken)
            .ConfigureAwait(false);
        if (details is null)
            return LoadedScript.Fail(ScriptStartResult.Failure($"Unknown server: {hostname}"));

        cancellationToken.ThrowIfCancellationRequested();
        var file = await queries.QueryAsync(new GetFileContentQuery(details.Id, normalized), cancellationToken)
            .ConfigureAwait(false);
        if (file is null)
            return LoadedScript.Fail(ScriptStartResult.Failure($"File not found: {normalized}"));

        async Task<string?> ReadIncludeAsync(string path)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var included = await queries.QueryAsync(new GetFileContentQuery(details.Id, path), cancellationToken)
                .ConfigureAwait(false);
            return included?.Content;
        }

        // Include resolution may complete synchronously for a script without includes;
        // run the Roslyn parse/analyze/emit path on the pool rather than the caller's UI thread.
        var compilation = await Task.Run(
            () => compiler.CompileAsync(file.Content, normalized, ReadIncludeAsync, cancellationToken),
            cancellationToken).ConfigureAwait(false);
        if (!compilation.Succeeded)
        {
            return LoadedScript.Fail(ScriptStartResult.Failure(
                $"Compilation failed for '{normalized}'.",
                compilation.Diagnostics.Select(diagnostic => diagnostic.ToString()).ToArray()));
        }

        return LoadedScript.Ok(game, queries, details, compilation, normalized);
    }

    private async Task RunAndObserveAsync(
        ScriptProcess process,
        ScriptCompilation compilation,
        ScriptApiAdapter api,
        IGame game,
        Actor actor)
    {
        var token = process.Cancellation.Token;
        var cancellationCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellationRegistration = token.Register(
            () => _ = CancelOwnedOperationsAndCompleteAsync(game, actor, cancellationCompletion));

        var terminalState = ScriptProcessState.Completed;
        Exception? failure = null;
        try
        {
            await runner.RunAsync(compilation, api, token, process.Args).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            terminalState = ScriptProcessState.Killed;
        }
        catch (Exception exception)
        {
            terminalState = ScriptProcessState.Failed;
            failure = exception;
        }
        finally
        {
            try
            {
                // Keep the process (and its RAM reservation) alive until its owned
                // operations have been cancelled and cancellation has propagated to child tasks.
                if (!token.IsCancellationRequested)
                    process.Cancellation.Cancel();
                await cancellationCompletion.Task.ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceWarning(
                    "Could not cancel operations for a finished script process: {0}", exception.Message);
            }
        }

        // Publish the terminal state only after cleanup. Kill/session replacement may
        // already have transitioned the process to Killed while execution was unwinding.
        if (process.TrySetState(ScriptProcessState.Running, terminalState))
        {
            if (terminalState == ScriptProcessState.Failed && failure is not null)
            {
                process.Failure = failure;
                NotifyFailed(process, failure);
            }
            else if (terminalState == ScriptProcessState.Completed)
            {
                NotifyCompleted(process);
            }
        }
    }

    private async Task NotifyTerminatedWhenExecutionCompletesAsync(ScriptProcess process)
    {
        // Observe outside the process task so termination is raised only after execution
        // has completed and the process no longer reserves RAM.
        if (process.Execution is { } execution)
            await execution.ConfigureAwait(false);

        Notify(nameof(ProcessTerminated), ProcessTerminated, process);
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

    private static async Task CancelOwnedOperationsAsync(IGame game, Actor actor)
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

    private void PublishOutput(int pid, string line)
    {
        var handlers = ProcessOutput;
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<int, string>)handler)(pid, line);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("A script output observer threw: {0}", exception);
            }
        }
    }

    private void NotifyStarted(ScriptProcess process) => Notify(nameof(ProcessStarted), ProcessStarted, process);

    private void NotifyCompleted(ScriptProcess process) => Notify(nameof(ProcessCompleted), ProcessCompleted, process);

    private void Notify(string eventName, Action<ScriptProcessInfo>? handlers, ScriptProcess process)
    {
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<ScriptProcessInfo>)handler)(process.Info);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError(
                    "A {0} observer threw for process {1}: {2}", eventName, process.Pid, exception);
            }
        }
    }

    private void NotifyFailed(ScriptProcess process, Exception failure)
    {
        var handlers = ProcessFailed;
        if (handlers is null)
            return;
        foreach (var handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<ScriptProcessInfo, Exception>)handler)(process.Info, failure);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError(
                    "A ProcessFailed observer threw for process {0}: {1}", process.Pid, exception);
            }
        }
    }

    /// <summary>
    /// The launcher a running script sees. It behaves like the service, but remembers which processes
    /// launched what, so saves can leave out processes that restarting their launcher recreates.
    /// </summary>
    private sealed class ChildLauncher(ScriptService service, IReadOnlyList<int> lineage) : IScriptLauncher
    {
        public event Action<ScriptProcessInfo>? ProcessStarted
        {
            add => service.ProcessStarted += value;
            remove => service.ProcessStarted -= value;
        }

        public event Action<ScriptProcessInfo>? ProcessCompleted
        {
            add => service.ProcessCompleted += value;
            remove => service.ProcessCompleted -= value;
        }

        public event Action<ScriptProcessInfo, Exception>? ProcessFailed
        {
            add => service.ProcessFailed += value;
            remove => service.ProcessFailed -= value;
        }

        public event Action<ScriptProcessInfo>? ProcessTerminated
        {
            add => service.ProcessTerminated += value;
            remove => service.ProcessTerminated -= value;
        }

        public event Action<int, string>? ProcessOutput
        {
            add => service.ProcessOutput += value;
            remove => service.ProcessOutput -= value;
        }

        public Task<ScriptStartResult> StartAsync(
            string hostname,
            string filename,
            IReadOnlyList<string> args,
            int threads,
            CancellationToken cancellationToken = default) =>
            service.StartCoreAsync(hostname, filename, args, threads, lineage, cancellationToken);

        public Task<ScriptRamResult> MeasureRamAsync(
            string hostname, string filename, CancellationToken cancellationToken = default) =>
            service.MeasureRamAsync(hostname, filename, cancellationToken);

        public Task<ScriptRamResult> MeasureRamForSourceAsync(
            string? hostname,
            string filename,
            string source,
            CancellationToken cancellationToken = default) =>
            service.MeasureRamForSourceAsync(hostname, filename, source, cancellationToken);

        public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) => service.ProcessesRunning(hostname);

        public bool Kill(int pid) => service.Kill(pid);

        public int KillAll() => service.KillAll();

        public bool ScriptRunning(string filename, string hostname) => service.ScriptRunning(filename, hostname);

        public Task<double> GetScriptRamAsync(
            string filename, string hostname, CancellationToken cancellationToken = default) =>
            service.GetScriptRamAsync(filename, hostname, cancellationToken);

        public double GetUsedRam(string hostname) => service.GetUsedRam(hostname);

        public double GetUsedRam(Guid serverId) => service.GetUsedRam(serverId);
    }

    private sealed record LoadedScript(
        IGame? Game,
        IGameQueries? Queries,
        ServerDetailsView? Details,
        ScriptCompilation? Compilation,
        string? NormalizedFilename,
        ScriptStartResult? Failure)
    {
        public static LoadedScript Ok(IGame game, IGameQueries queries, ServerDetailsView details, ScriptCompilation compilation, string normalized) =>
            new(game, queries, details, compilation, normalized, null);

        public static LoadedScript Fail(ScriptStartResult failure) =>
            new(null, null, null, null, null, failure);

        public (IGame Game, IGameQueries Queries, ServerDetailsView Details, ScriptCompilation Compilation) Resolve() =>
            (Game!, Queries!, Details!, Compilation!);
    }
}
