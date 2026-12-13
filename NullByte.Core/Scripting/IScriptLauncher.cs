namespace NullByte.Core.Scripting;

/// <summary>Lifecycle state of a launched script process.</summary>
public enum ScriptProcessState
{
    Running,
    Completed,
    Failed,
    Killed,
}

/// <summary>Immutable description of one launched script process.</summary>
public sealed record ScriptProcessInfo(
    int Pid,
    string Filename,
    IReadOnlyList<string> Args,
    int Threads,
    string Hostname,
    ScriptProcessState State,
    double RamCost);

/// <summary>Severity of a structured script diagnostic.</summary>
public enum ScriptDiagnosticSeverity
{
    Warning,
    Error,
}

/// <summary>
/// One structured compiler/analyzer diagnostic for player-written script source.
/// Line/column are 1-based and refer to <paramref name="File"/> when set.
/// </summary>
public sealed record ScriptDiagnosticInfo(
    string Id,
    string Message,
    ScriptDiagnosticSeverity Severity,
    int Line,
    int Column,
    string? File = null,
    int EndLine = 0,
    int EndColumn = 0)
{
    public override string ToString() =>
        Line > 0
            ? $"{File ?? "script.cs"}({Line},{Column}): {Severity.ToString().ToLowerInvariant()} {Id}: {Message}"
            : $"{Severity.ToString().ToLowerInvariant()} {Id}: {Message}";
}

/// <summary>Outcome of attempting to start a script process.</summary>
public sealed record ScriptStartResult(
    bool Succeeded,
    int Pid,
    string? FailureMessage,
    IReadOnlyList<ScriptDiagnosticInfo> Diagnostics)
{
    public static ScriptStartResult Success(int pid, IReadOnlyList<ScriptDiagnosticInfo>? diagnostics = null) =>
        new(true, pid, null, diagnostics ?? []);

    public static ScriptStartResult Failure(string message, IReadOnlyList<ScriptDiagnosticInfo>? diagnostics = null) =>
        new(false, 0, message, diagnostics ?? []);
}

/// <summary>One component of a script's static RAM cost breakdown (base cost or one API method).</summary>
public sealed record ScriptRamComponentInfo(string Label, double CostGb);

/// <summary>Outcome of measuring a script's static RAM cost (per thread).</summary>
public sealed record ScriptRamResult(
    bool Succeeded,
    double RamCost,
    string? FailureMessage,
    IReadOnlyList<ScriptDiagnosticInfo> Diagnostics,
    IReadOnlyList<ScriptRamComponentInfo> Breakdown)
{
    public static ScriptRamResult Success(
        double ramCost,
        IReadOnlyList<ScriptDiagnosticInfo>? diagnostics = null,
        IReadOnlyList<ScriptRamComponentInfo>? breakdown = null) =>
        new(true, ramCost, null, diagnostics ?? [], breakdown ?? []);

    public static ScriptRamResult Failure(string message, IReadOnlyList<ScriptDiagnosticInfo>? diagnostics = null) =>
        new(false, 0, message, diagnostics ?? [], []);
}

/// <summary>
/// Port through which the terminal and scripts launch and manage player
/// script processes. Implemented by the scripting host (which depends on
/// Core, never the reverse); Core ships a null implementation that reports
/// scripting as unavailable.
/// </summary>
/// <remarks>
/// Implementations must be thread-safe: terminal commands call the
/// synchronous members on the terminal thread while process events and
/// output originate from script execution threads. <see cref="Kill"/>/
/// <see cref="KillAll"/> must not block waiting for the game-owner thread.
/// </remarks>
public interface IScriptLauncher
{
    /// <summary>Raised after a process is created, before its code runs.</summary>
    event Action<ScriptProcessInfo>? ProcessStarted;

    /// <summary>Raised when a process finishes normally.</summary>
    event Action<ScriptProcessInfo>? ProcessCompleted;

    /// <summary>Raised when a process terminates with an exception.</summary>
    event Action<ScriptProcessInfo, Exception>? ProcessFailed;

    /// <summary>
    /// Raised when a process is killed (explicit kill or session replacement) after
    /// cancellation has unwound. Killed processes fire neither Completed nor Failed.
    /// </summary>
    event Action<ScriptProcessInfo>? ProcessKilled;

    /// <summary>Raised after execution and cancellation cleanup finish and the process releases RAM.</summary>
    event Action<ScriptProcessInfo>? ProcessTerminated;

    /// <summary>Raised for each line a process prints (process id, line).</summary>
    event Action<int, string>? ProcessOutput;

    /// <summary>
    /// Compiles and starts a script stored on the named server. Returns
    /// immediately after starting the process; the script runs in the
    /// background and its output flows through <see cref="ProcessOutput"/>.
    /// </summary>
    Task<ScriptStartResult> StartAsync(
        string hostname,
        string filename,
        IReadOnlyList<string> args,
        int threads,
        CancellationToken cancellationToken = default);

    /// <summary>Measures the static RAM cost (per thread) of a script file without running it.</summary>
    Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Measures the static RAM cost using an in-memory source buffer for the primary file.
    /// Included files are still resolved from the host server's virtual file system.
    /// Implementations that do not support buffer measurement fall back to file measurement.
    /// </summary>
    Task<ScriptRamResult> MeasureRamAsync(
        string hostname,
        string filename,
        string sourceText,
        CancellationToken cancellationToken = default) =>
        MeasureRamAsync(hostname, filename, cancellationToken);

    /// <summary>Lists live processes (running, or killed but not yet unwound) for the named server.</summary>
    IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname);

    /// <summary>Requests cancellation of one running process.</summary>
    bool Kill(int pid);

    /// <summary>Requests cancellation of every running process.</summary>
    int KillAll();

    /// <summary>Whether a script file is currently running on the named server.</summary>
    bool ScriptRunning(string filename, string hostname);

    /// <summary>Static RAM cost (per thread) of a script file, or 0 if it cannot be measured.</summary>
    Task<double> GetScriptRamAsync(string filename, string hostname, CancellationToken cancellationToken = default);

    /// <summary>RAM (GB) reserved by live processes on the named server.</summary>
    double GetUsedRam(string hostname);

    /// <summary>RAM (GB) reserved by live processes on the server with this identity (rename-safe).</summary>
    double GetUsedRam(Guid serverId);
}
