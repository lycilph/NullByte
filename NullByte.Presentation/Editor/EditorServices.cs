using NullByte.Core.Gameplay.Scripting;
using NullByte.Scripting;
using System.Reactive.Linq;

namespace NullByte.Presentation.Editor;

public interface IEditorDialogs
{
    Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmLabel,
        string cancelLabel,
        CancellationToken cancellationToken = default);

    Task ShowInformationAsync(
        string title,
        string message,
        CancellationToken cancellationToken = default);
}

public interface IEditorScriptService
{
    Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        string sourceText,
        CancellationToken cancellationToken = default);

    Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default);

    Task<bool> KillAsync(int pid, CancellationToken cancellationToken = default);

    IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname);

    event Action<ScriptProcessInfo>? ProcessTerminated;
}

public sealed class EditorScriptService : IEditorScriptService, IDisposable
{
    private readonly ScriptRuntime runtime;

    public EditorScriptService(ScriptRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        this.runtime = runtime;
        runtime.ProcessTerminated += OnProcessTerminated;
    }

    public event Action<ScriptProcessInfo>? ProcessTerminated;

    public Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        string sourceText,
        CancellationToken cancellationToken = default) =>
        runtime.MeasureRamAsync(hostname, filename, sourceText, cancellationToken);

    public Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default) =>
        runtime.StartAsync(hostname, filename, args, threads, cancellationToken);

    public Task<bool> KillAsync(int pid, CancellationToken cancellationToken = default) =>
        runtime.KillAsync(pid, cancellationToken);

    public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) =>
        runtime.ProcessesRunning(hostname);

    public void Dispose() => runtime.ProcessTerminated -= OnProcessTerminated;

    private void OnProcessTerminated(ScriptProcessInfo process) => ProcessTerminated?.Invoke(process);
}

public sealed class NullEditorScriptService : IEditorScriptService
{
    public event Action<ScriptProcessInfo>? ProcessTerminated
    {
        add { }
        remove { }
    }

    public Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        string sourceText,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ScriptRamResult.Failure("Script analysis is unavailable."));

    public Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ScriptStartResult.Failure("Script execution is unavailable."));

    public Task<bool> KillAsync(int pid, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) => [];
}
