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
        double ramCost)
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
            var process = new ScriptProcess(pid, filename, hostServerId, hostname, args.ToArray(), threads, ramCost);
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

    /// <summary>Live processes: running, or killed but not yet unwound (execution still in flight).</summary>
    public IReadOnlyList<ScriptProcess> LiveForHost(Guid hostServerId)
    {
        lock (gate)
            return processes.Values
                .Where(process => process.HostServerId == hostServerId && IsLive(process))
                .OrderBy(process => process.Pid)
                .ToArray();
    }

    public IReadOnlyList<ScriptProcess> LiveForHostname(string hostname)
    {
        lock (gate)
            return processes.Values
                .Where(process => IsLive(process) &&
                                  string.Equals(process.Hostname, hostname, StringComparison.OrdinalIgnoreCase))
                .OrderBy(process => process.Pid)
                .ToArray();
    }

    private static bool IsLive(ScriptProcess process) =>
        process.State == ScriptProcessState.Running ||
        (process.State == ScriptProcessState.Killed && process.Execution is not { IsCompleted: true });

    /// <summary>Atomically transitions a process from the expected state; false when it has already moved on (for example a kill racing completion).</summary>
    public bool TryTransition(ScriptProcess process, ScriptProcessState expected, ScriptProcessState next)
    {
        lock (gate)
        {
            if (process.State != expected)
                return false;
            process.State = next;
            return true;
        }
    }

    public void Remove(ScriptProcess process)
    {
        lock (gate)
            processes.Remove(process.Pid);
    }

    public bool Kill(int pid)
    {
        ScriptProcess? process;
        lock (gate)
        {
            if (!processes.TryGetValue(pid, out process) || process.State != ScriptProcessState.Running)
                return false;
            process.State = ScriptProcessState.Killed;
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
                process.State = ScriptProcessState.Killed;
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
