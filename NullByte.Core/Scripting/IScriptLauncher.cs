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

/// <summary>Severity of a diagnostic reported against player-written script source.</summary>
public enum ScriptRamDiagnosticSeverity
{
    Warning,
    Error,
}

/// <summary>
/// One structured diagnostic from measuring/compiling player script source.
/// Line and column are 1-based; zero means no source position is available.
/// </summary>
public sealed record ScriptRamDiagnostic(
    string Id,
    string Message,
    ScriptRamDiagnosticSeverity Severity,
    string? File,
    int Line,
    int Column);

/// <summary>One component of a script's static RAM cost (for example the base cost or one distinct API call).</summary>
public sealed record ScriptRamCostEntry(string Label, double RamCost);

/// <summary>Outcome of attempting to start a script process.</summary>
public sealed record ScriptStartResult(
    bool Succeeded,
    int Pid,
    string? FailureMessage,
    IReadOnlyList<string> Diagnostics)
{
    public static ScriptStartResult Success(int pid, IReadOnlyList<string>? diagnostics = null) =>
        new(true, pid, null, diagnostics ?? []);

    public static ScriptStartResult Failure(string message, IReadOnlyList<string>? diagnostics = null) =>
        new(false, 0, message, diagnostics ?? []);
}

/// <summary>Outcome of measuring a script's static RAM cost (per thread).</summary>
public sealed record ScriptRamResult(
    bool Succeeded,
    double RamCost,
    string? FailureMessage,
    IReadOnlyList<string> Diagnostics,
    IReadOnlyList<ScriptRamCostEntry>? Breakdown = null,
    IReadOnlyList<ScriptRamDiagnostic>? SourceDiagnostics = null)
{
    public static ScriptRamResult Success(
        double ramCost,
        IReadOnlyList<ScriptRamCostEntry>? breakdown = null,
        IReadOnlyList<ScriptRamDiagnostic>? sourceDiagnostics = null) =>
        new(true, ramCost, null, [], breakdown ?? [], sourceDiagnostics ?? []);

    public static ScriptRamResult Failure(
        string message,
        IReadOnlyList<string>? diagnostics = null,
        IReadOnlyList<ScriptRamDiagnostic>? sourceDiagnostics = null) =>
        new(false, 0, message, diagnostics ?? [], [], sourceDiagnostics ?? []);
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
    /// Raised after process execution and cancellation cleanup have finished, for every
    /// terminal state including killed processes. At this point its RAM reservation is released.
    /// </summary>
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
    /// Measures the static RAM cost (per thread) of script source supplied by the caller
    /// (for example an editor buffer that has not been saved yet), without running it.
    /// <paramref name="hostname"/> selects the server whose saved files resolve
    /// <c>#include</c> libraries; pass null or empty when no server context is available,
    /// in which case includes cannot be resolved.
    /// </summary>
    Task<ScriptRamResult> MeasureRamForSourceAsync(
        string? hostname,
        string filename,
        string source,
        CancellationToken cancellationToken = default);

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
