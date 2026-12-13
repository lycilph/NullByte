using System.Collections.Immutable;

namespace NullByte.Core.Scripting;

/// <summary>
/// Launch description of a running script process. It holds exactly what is needed to start
/// the script anew: where it lives, its arguments, its thread count and the contents of its
/// process-local storage. Execution state (locals, pending operations, the PID) is deliberately
/// never part of it; the storage is data the script explicitly put there, not a snapshot of its
/// execution.
/// </summary>
public sealed record PersistedScriptProcess(
    Guid HostServerId,
    string Filename,
    IReadOnlyList<string> Args,
    int Threads)
{
    /// <summary>
    /// Stable identity of this process's storage bucket, assigned when the process is first
    /// launched and carried across restarts so the restarted process reattaches to its previous
    /// storage. <see cref="Guid.Empty"/> means the record carries no identity (for example a
    /// record written before storage existed); the restarted process then gets a fresh one.
    /// </summary>
    public Guid StorageId { get; init; }

    /// <summary>The process-local storage contents at capture time; empty by default.</summary>
    public ImmutableDictionary<string, PersistedScriptValue> Storage { get; init; }
        = ImmutableDictionary<string, PersistedScriptValue>.Empty;
}

/// <summary>Outcome of trying to restart one persisted script process.</summary>
/// <param name="Process">The launch record that was restarted.</param>
/// <param name="Hostname">The host server's current hostname, or null when the server could not be resolved.</param>
/// <param name="Result">The start result of the new process.</param>
public sealed record ScriptRestartOutcome(
    PersistedScriptProcess Process,
    string? Hostname,
    ScriptStartResult Result)
{
    /// <summary>One-line, player-facing description of this restart attempt.</summary>
    public string Describe()
    {
        var host = Hostname ?? "an unknown server";
        return Result.Succeeded
            ? $"Restarted {Process.Filename} on {host} (PID {Result.Pid})."
            : $"Could not restart {Process.Filename} on {host}: {Result.FailureMessage ?? "unknown error"}";
    }
}

/// <summary>
/// Port through which save coordination persists running script processes. A script is
/// saved as a launch record — including the contents of its process-local storage, which is
/// data the script explicitly stored rather than execution state — and, when a save is loaded,
/// started anew from the top with that storage restored. Implemented by the scripting host (which
/// depends on Core, never the reverse).
/// </summary>
/// <remarks>Implementations must be thread-safe; both members may be called from any thread.</remarks>
public interface IScriptProcessPersistence
{
    /// <summary>Raised once per persisted process after its restart was attempted.</summary>
    event Action<ScriptRestartOutcome>? ProcessRestartAttempted;

    /// <summary>
    /// Returns launch records for the running processes that must be saved, ordered by their
    /// original start. Processes that a still-running script launched are not included,
    /// because restarting that script launches them again.
    /// </summary>
    IReadOnlyList<PersistedScriptProcess> CaptureProcesses();

    /// <summary>
    /// Starts the given processes anew against the active game session. Returns immediately:
    /// compilation and launch happen in the background and each attempt is reported through
    /// <see cref="ProcessRestartAttempted"/>. Processes that cannot be restarted (missing
    /// file, missing server, no root access, not enough RAM) are reported and skipped.
    /// </summary>
    void BeginRestart(IReadOnlyList<PersistedScriptProcess> processes);
}
