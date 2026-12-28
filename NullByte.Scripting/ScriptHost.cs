using NullByte.Core.Contracts;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting;

public enum ScriptRunStatus
{
    Succeeded,
    CompilationFailed,
    Failed,
    Canceled
}

public sealed record ScriptRunResult(
    ScriptRunStatus Status,
    IReadOnlyList<ScriptDiagnostic> Diagnostics,
    string? Error)
{
    public bool Succeeded => Status == ScriptRunStatus.Succeeded;
}

/// <summary>
/// Legacy source-run facade over <see cref="ScriptRuntime"/>. File-backed processes and terminal
/// composition use <see cref="ScriptRuntime"/> directly.
/// </summary>
public sealed class ScriptHost : IDisposable
{
    private readonly ScriptRuntime runtime;

    public ScriptHost(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        runtime = game is IGameSession session
            ? new ScriptRuntime(session)
            : new ScriptRuntime(game);
    }

    public Task<ScriptRunResult> RunAsync(
        string scriptId,
        string source,
        Action<string> output,
        CancellationToken cancellationToken = default,
        string hostname = "home",
        string filename = "script.cs",
        IReadOnlyList<string>? args = null) =>
        runtime.RunSourceAsync(
            scriptId,
            source,
            output,
            cancellationToken,
            hostname,
            filename,
            args);

    public void Dispose() => runtime.Dispose();
}
