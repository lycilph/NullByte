using NullByte.Core.Scripting;

namespace NullByte.Scripting.Runtime;

/// <summary>
/// Owns launched script processes and their PIDs. Thread-safe: script
/// execution, terminal commands and session replacement all reach it
/// from different threads.
/// </summary>
internal sealed class ScriptProcessManager
{
    private readonly object gate = new();
    private readonly Dictionary<int, ScriptProcess> processes = [];
    private int nextPid = 1;

    public ScriptProcess Create(
        string filename,
        Guid hostServerId,
        string hostname,
        IReadOnlyList<string> args,
        int threads,
        double ramCost,
        IReadOnlyList<int>? ancestorPids = null,
        Guid storageId = default,
        ScriptStorageDictionary? storage = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        if (!double.IsFinite(ramCost) || ramCost < 0)
            throw new ArgumentOutOfRangeException(nameof(ramCost));

        lock (gate)
        {
            var pid = AllocatePidLocked();
            var process = new ScriptProcess(
                pid, filename, hostServerId, hostname, args.ToArray(), threads, ramCost, ancestorPids?.ToArray(), storageId, storage);
            processes.Add(pid, process);
            return process;
        }
    }

    public IReadOnlyList<ScriptProcess> Processes
    {
        get
        {
            lock (gate)
                return processes.Values.OrderBy(process => process.Pid).ToArray();
        }
    }

    /// <summary>
    /// Running processes that must be saved: those that no running script will launch again.
    /// A process is left out when any of its ancestors (even through finished ones) is still
    /// running, because restarting that ancestor re-launches it.
    /// </summary>
    public IReadOnlyList<ScriptProcess> PersistableProcesses()
    {
        lock (gate)
        {
            var running = processes.Values
                .Where(process => process.State == ScriptProcessState.Running)
                .ToArray();
            var runningPids = running.Select(process => process.Pid).ToHashSet();
            return running
                .Where(process => !process.AncestorPids.Any(runningPids.Contains))
                .OrderBy(process => process.Pid)
                .ToArray();
        }
    }

    /// <summary>Executions that have not finished unwinding yet (including killed processes).</summary>
    public Task[] PendingExecutions()
    {
        lock (gate)
            return processes.Values
                .Select(process => process.Execution)
                .OfType<Task>()
                .Where(execution => !execution.IsCompleted)
                .ToArray();
    }

    public IReadOnlyList<ScriptProcess> RunningForHost(Guid hostServerId)
    {
        lock (gate)
            return processes.Values
                // A killed process still owns its RAM reservation while its execution
                // is unwinding and its cancellation cleanup is being processed.
                .Where(process => process.HostServerId == hostServerId &&
                                  (process.State == ScriptProcessState.Running ||
                                   process.Execution is null or { IsCompleted: false }))
                .OrderBy(process => process.Pid)
                .ToArray();
    }

    public IReadOnlyList<ScriptProcess> RunningForHostname(string hostname)
    {
        lock (gate)
            return processes.Values
                .Where(process => process.State == ScriptProcessState.Running &&
                                  string.Equals(process.Hostname, hostname, StringComparison.OrdinalIgnoreCase))
                .OrderBy(process => process.Pid)
                .ToArray();
    }

    public bool Kill(int pid)
    {
        ScriptProcess? process;
        lock (gate)
        {
            if (!processes.TryGetValue(pid, out process) || process.State != ScriptProcessState.Running)
                return false;
            if (!process.TrySetState(ScriptProcessState.Running, ScriptProcessState.Killed))
                return false;
        }

        process.Cancellation.Cancel();
        return true;
    }

    public int KillAll()
    {
        var toCancel = new List<ScriptProcess>();
        lock (gate)
        {
            foreach (var process in processes.Values)
            {
                if (process.State != ScriptProcessState.Running)
                    continue;
                if (process.TrySetState(ScriptProcessState.Running, ScriptProcessState.Killed))
                    toCancel.Add(process);
            }
        }

        foreach (var process in toCancel)
            process.Cancellation.Cancel();
        return toCancel.Count;
    }

    public void RemoveCompleted()
    {
        var toDispose = new List<ScriptProcess>();
        lock (gate)
        {
            var completed = processes.Values
                .Where(process => process.State != ScriptProcessState.Running && process.Execution is { IsCompleted: true })
                .ToArray();
            foreach (var process in completed)
            {
                processes.Remove(process.Pid);
                toDispose.Add(process);
            }
        }

        foreach (var process in toDispose)
            process.Cancellation.Dispose();
    }

    private int AllocatePidLocked()
    {
        while (processes.ContainsKey(nextPid))
        {
            nextPid++;
            if (nextPid == int.MaxValue)
                nextPid = 1;
        }

        return nextPid++;
    }
}
