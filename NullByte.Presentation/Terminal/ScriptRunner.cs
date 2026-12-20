using NullByte.Scripting;
using System.Reactive.Subjects;

namespace NullByte.Presentation.Terminal;

public sealed class ScriptRunner : IDisposable
{
    private readonly ScriptHost scripts;
    private readonly Subject<TerminalEntry> notifications = new();
    private long nextScriptId;

    public ScriptRunner(ScriptHost scripts)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        this.scripts = scripts;
    }

    public IObservable<TerminalEntry> Notifications => notifications;

    public void Start(string path, string source, CancellationToken cancellationToken)
    {
        var scriptId = $"script-{Interlocked.Increment(ref nextScriptId)}";

        // Scripts run in the background so the terminal stays responsive; output and diagnostics
        // arrive through Notifications. The start entry is published first to preserve ordering.
        notifications.OnNext(new TerminalEntry(
            $"Started {scriptId} from {path}.",
            TerminalEntryKind.System));
        _ = RunInBackgroundAsync(scriptId, source, cancellationToken);
    }

    public void Dispose() => notifications.Dispose();

    private async Task RunInBackgroundAsync(string scriptId, string source, CancellationToken cancellationToken)
    {
        try
        {
            var result = await scripts.RunAsync(
                scriptId,
                source,
                line => notifications.OnNext(new TerminalEntry(line, TerminalEntryKind.Output)),
                cancellationToken).ConfigureAwait(false);

            PublishScriptResult(scriptId, result);
        }
        catch (Exception exception)
        {
            notifications.OnNext(TerminalFormat.Error($"{scriptId}: {exception.Message}"));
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
}
