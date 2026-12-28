using NullByte.Scripting;
using NullByte.Scripting.Compilation;
using System.Reactive.Subjects;

namespace NullByte.Presentation.Terminal;

/// <summary>
/// Thin bridge from <see cref="ScriptRuntime"/> notifications to terminal transcript entries.
/// Output lines are forwarded verbatim; start, failure, cancellation, restart and diagnostic
/// notices carry the process identity.
/// </summary>
public sealed class ScriptRunner : IDisposable
{
    private readonly Subject<TerminalEntry> notifications = new();
    private readonly IDisposable subscription;
    private readonly Lock gate = new();
    private bool disposed;

    public ScriptRunner(ScriptRuntime scripts)
    {
        ArgumentNullException.ThrowIfNull(scripts);
        subscription = scripts.Notifications.Subscribe(OnNotification);
    }

    public IObservable<TerminalEntry> Notifications => notifications;

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;
            disposed = true;
        }

        subscription.Dispose();
        notifications.OnCompleted();
        notifications.Dispose();
    }

    private void OnNotification(ScriptNotification notification)
    {
        switch (notification)
        {
            case ScriptStartedNotification started:
                Publish(new TerminalEntry(
                    $"Running {started.Filename} (PID {started.Pid}).",
                    TerminalEntryKind.System));
                foreach (var diagnostic in started.Diagnostics)
                    Publish(DiagnosticEntry(diagnostic));
                break;
            case ScriptOutputNotification output:
                Publish(new TerminalEntry(output.Line, TerminalEntryKind.Output));
                break;
            case ScriptFailedNotification failed:
                Publish(TerminalFormat.Error(
                    $"Script {failed.Pid} ({failed.Filename}) failed: {failed.Error}"));
                break;
            case ScriptCanceledNotification canceled:
                Publish(new TerminalEntry(
                    $"Script {canceled.Pid} ({canceled.Filename}) canceled.",
                    TerminalEntryKind.System));
                break;
            case ScriptRestartAttemptedNotification restart:
                Publish(new TerminalEntry(restart.Outcome.Describe(), TerminalEntryKind.System));
                if (!restart.Outcome.Result.Succeeded)
                {
                    foreach (var diagnostic in restart.Outcome.Result.Diagnostics)
                        Publish(DiagnosticEntry(diagnostic));
                }
                break;
        }
    }

    private static TerminalEntry DiagnosticEntry(ScriptDiagnostic diagnostic) =>
        TerminalFormat.Error(diagnostic.ToString());

    private void Publish(TerminalEntry entry)
    {
        lock (gate)
        {
            if (disposed)
                return;

            try
            {
                notifications.OnNext(entry);
            }
            catch
            {
                // Terminal listener failures must not fault the script runtime.
            }
        }
    }
}
