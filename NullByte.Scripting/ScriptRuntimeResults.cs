using NullByte.Core.Gameplay.Scripting;
using NullByte.Scripting.Compilation;

namespace NullByte.Scripting;

/// <summary>Outcome of attempting to start a file-backed script process.</summary>
public sealed record ScriptStartResult(
    bool Succeeded,
    int Pid,
    string? FailureMessage,
    IReadOnlyList<ScriptDiagnostic> Diagnostics,
    string? RejectionCode = null)
{
    public static ScriptStartResult Success(int pid, IReadOnlyList<ScriptDiagnostic>? diagnostics = null) =>
        new(true, pid, null, diagnostics ?? []);

    public static ScriptStartResult Failure(
        string message,
        IReadOnlyList<ScriptDiagnostic>? diagnostics = null,
        string? rejectionCode = null) =>
        new(false, 0, message, diagnostics ?? [], rejectionCode);
}

/// <summary>One component of a script's static RAM cost breakdown (base cost or one API member).</summary>
public sealed record ScriptRamComponent(string Label, double CostGb);

/// <summary>Outcome of measuring a script's static RAM cost per thread.</summary>
public sealed record ScriptRamResult(
    bool Succeeded,
    double RamCost,
    string? FailureMessage,
    IReadOnlyList<ScriptDiagnostic> Diagnostics,
    IReadOnlyList<ScriptRamComponent> Breakdown)
{
    public static ScriptRamResult Success(
        double ramCost,
        IReadOnlyList<ScriptDiagnostic>? diagnostics = null,
        IReadOnlyList<ScriptRamComponent>? breakdown = null) =>
        new(true, ramCost, null, diagnostics ?? [], breakdown ?? []);

    public static ScriptRamResult Failure(
        string message,
        IReadOnlyList<ScriptDiagnostic>? diagnostics = null) =>
        new(false, 0d, message, diagnostics ?? [], []);
}

/// <summary>Outcome of trying to restart one persisted script process.</summary>
public sealed record ScriptRestartOutcome(
    PersistedScriptProcess Process,
    string? Hostname,
    ScriptStartResult Result)
{
    public string Describe()
    {
        var host = Hostname ?? "an unknown server";
        return Result.Succeeded
            ? $"Restarted {Process.Filename} on {host} (PID {Result.Pid})."
            : $"Could not restart {Process.Filename} on {host}: {Result.FailureMessage ?? "unknown error"}";
    }
}

/// <summary>Notification emitted by <see cref="ScriptRuntime"/> for terminal and presentation wiring.</summary>
public abstract record ScriptNotification;

/// <summary>A file-backed script process has started and is about to execute.</summary>
public sealed record ScriptStartedNotification(
    int Pid,
    string Hostname,
    string Filename,
    int Threads,
    double RamCost,
    IReadOnlyList<ScriptDiagnostic> Diagnostics) : ScriptNotification;

/// <summary>One line printed by a file-backed script process.</summary>
public sealed record ScriptOutputNotification(
    int Pid,
    string Filename,
    string Line) : ScriptNotification;

/// <summary>A file-backed script process failed at runtime.</summary>
public sealed record ScriptFailedNotification(
    int Pid,
    string Hostname,
    string Filename,
    string Error) : ScriptNotification;

/// <summary>A file-backed script process was canceled or killed.</summary>
public sealed record ScriptCanceledNotification(
    int Pid,
    string Hostname,
    string Filename) : ScriptNotification;

/// <summary>A persisted script process restart attempt completed.</summary>
public sealed record ScriptRestartAttemptedNotification(ScriptRestartOutcome Outcome) : ScriptNotification;
