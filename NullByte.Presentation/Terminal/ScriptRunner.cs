using NullByte.Scripting;
using System.Reactive.Subjects;

namespace NullByte.Presentation.Terminal;

public sealed class ScriptRunner : IDisposable
{
    private readonly ScriptHost scripts;
    private readonly Subject<TerminalEntry> notifications = new();
    private readonly Lock gate = new();
    private readonly HashSet<ScriptRun> activeRuns = [];
    private long nextScriptId;
    private bool disposed;

    public ScriptRunner(ScriptHost scripts)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        this.scripts = scripts;
    }

    public IObservable<TerminalEntry> Notifications => notifications;

    public void Start(string hostname, string path, string source, CancellationToken cancellationToken)
    {
        var scriptId = $"script-{Interlocked.Increment(ref nextScriptId)}";
        ScriptRun run;
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            run = new ScriptRun(CancellationTokenSource.CreateLinkedTokenSource(cancellationToken));
            activeRuns.Add(run);
        }

        // Scripts run in the background so the terminal stays responsive; output and diagnostics
        // arrive through Notifications. The start entry is published first to preserve ordering.
        notifications.OnNext(new TerminalEntry(
            $"Started {scriptId} from {path}.",
            TerminalEntryKind.System));
        _ = RunInBackgroundAsync(scriptId, hostname, path, source, run);
    }

    public Task CancelAllAsync()
    {
        ScriptRun[] runs;
        lock (gate)
            runs = activeRuns.ToArray();

        foreach (var run in runs)
            Cancel(run);

        var completions = new Task[runs.Length];
        for (var index = 0; index < runs.Length; index++)
            completions[index] = runs[index].Completion.Task;

        return Task.WhenAll(completions);
    }

    public void Dispose()
    {
        ScriptRun[] runs;
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
            runs = activeRuns.ToArray();
        }

        foreach (var run in runs)
            Cancel(run);

        notifications.Dispose();
    }

    private static void Cancel(ScriptRun run)
    {
        try
        {
            run.Cancellation.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The run finished between the snapshot and cancellation.
        }
    }

    private async Task RunInBackgroundAsync(
        string scriptId,
        string hostname,
        string filename,
        string source,
        ScriptRun run)
    {
        try
        {
            var result = await scripts.RunAsync(
                scriptId,
                source,
                line => notifications.OnNext(new TerminalEntry(line, TerminalEntryKind.Output)),
                run.Cancellation.Token,
                hostname,
                filename).ConfigureAwait(false);

            PublishScriptResult(scriptId, result);
        }
        catch (Exception exception)
        {
            notifications.OnNext(TerminalFormat.Error($"{scriptId}: {exception.Message}"));
        }
        finally
        {
            lock (gate)
                activeRuns.Remove(run);
            run.Cancellation.Dispose();
            run.Completion.TrySetResult();
        }
    }

    private void PublishScriptResult(string scriptId, ScriptRunResult result)
    {
        if (result.Diagnostics.Count > 0)
        {
            foreach (var diagnostic in result.Diagnostics)
            {
                notifications.OnNext(TerminalFormat.Error(
                    $"{scriptId}: {diagnostic.Id} at line {diagnostic.Line}, column {diagnostic.Column}: {diagnostic.Message}"));
            }

            return;
        }

        switch (result.Status)
        {
            case ScriptRunStatus.Canceled:
                notifications.OnNext(new TerminalEntry($"Script {scriptId} canceled.", TerminalEntryKind.System));
                break;
            case ScriptRunStatus.Failed:
                notifications.OnNext(TerminalFormat.Error($"Script {scriptId} failed: {result.Error ?? "unknown error"}"));
                break;
            case ScriptRunStatus.CompilationFailed:
                notifications.OnNext(TerminalFormat.Error($"{scriptId}: {result.Error ?? "Script compilation failed."}"));
                break;
        }
    }

    private sealed class ScriptRun(CancellationTokenSource cancellation)
    {
        public CancellationTokenSource Cancellation { get; } = cancellation;

        public TaskCompletionSource Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
