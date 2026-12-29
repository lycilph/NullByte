using System.Diagnostics;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

/// <summary>
/// Loop-owned authoritative script process state: active process records, PID allocation,
/// RAM reservations, process-local storage and restored pending restarts.
/// </summary>
internal sealed class ScriptState
{
    [DebuggerDisplay("#{Pid} {Filename}, host = {HostServerId}, threads = {Threads}, state = {State}")]
    internal sealed class ScriptProcessRecord(
        int pid,
        ServerId hostServerId,
        string filename,
        ImmutableArray<string> args,
        int threads,
        double ramCost,
        ImmutableArray<int> ancestorPids,
        Guid storageId,
        Dictionary<string, PersistedScriptValue> storage)
    {
        public int Pid { get; } = pid;

        public ServerId HostServerId { get; } = hostServerId;

        public string Filename { get; } = filename;

        public ImmutableArray<string> Args { get; } = args;

        public int Threads { get; } = threads;

        public double RamCost { get; } = ramCost;

        public ImmutableArray<int> AncestorPids { get; } = ancestorPids;

        public Guid StorageId { get; } = storageId;

        public Dictionary<string, PersistedScriptValue> Storage { get; } = storage;

        public ScriptProcessState State { get; set; } = ScriptProcessState.Running;

        public ScriptProcessInfo ToInfo(string hostname) => new(
            Pid,
            Filename,
            Args,
            Threads,
            HostServerId,
            hostname,
            State,
            RamCost,
            AncestorPids);
    }

    private readonly Dictionary<int, ScriptProcessRecord> processes = [];
    private readonly List<PersistedScriptProcess> pendingRestarts = [];
    private int nextPid = 1;

    public int NextPid => nextPid;

    public void ContinuePidSequence(int nextPid)
    {
        if (nextPid < 1)
            throw new ArgumentOutOfRangeException(nameof(nextPid));
        this.nextPid = nextPid;
    }

    public ScriptProcessRecord AddProcess(
        ServerId hostServerId,
        string filename,
        ImmutableArray<string> args,
        int threads,
        double ramCost,
        ImmutableArray<int> ancestorPids,
        Guid storageId,
        ImmutableDictionary<string, PersistedScriptValue> storage)
    {
        var pid = nextPid++;
        var record = new ScriptProcessRecord(
            pid,
            hostServerId,
            filename,
            args,
            threads,
            ramCost,
            ancestorPids,
            storageId == Guid.Empty ? Guid.NewGuid() : storageId,
            new Dictionary<string, PersistedScriptValue>(storage, StringComparer.Ordinal));
        processes.Add(pid, record);
        return record;
    }

    public ScriptProcessRecord? Find(int pid) =>
        processes.GetValueOrDefault(pid);

    public bool RemoveProcess(int pid) =>
        processes.Remove(pid);

    public double GetUsedRam(ServerId serverId) =>
        processes.Values
            .Where(process => process.HostServerId == serverId)
            .OrderBy(process => process.Pid)
            .Sum(process => process.RamCost);

    public ImmutableArray<ScriptProcessInfo> GetRunningProcesses(
        ServerId serverId,
        Func<ServerId, string> hostnameFor)
    {
        var hostname = hostnameFor(serverId);
        return processes.Values
            .Where(process => process.HostServerId == serverId && process.State == ScriptProcessState.Running)
            .OrderBy(process => process.Pid)
            .Select(process => process.ToInfo(hostname))
            .ToImmutableArray();
    }

    public ImmutableArray<int> MarkAllRunningKilled()
    {
        var killed = new List<int>();
        foreach (var process in processes.Values
                     .Where(process => process.State == ScriptProcessState.Running)
                     .OrderBy(process => process.Pid))
        {
            process.State = ScriptProcessState.Killed;
            process.Storage.Clear();
            killed.Add(process.Pid);
        }

        return killed.ToImmutableArray();
    }

    public bool SetStorage(int pid, string key, PersistedScriptValue value)
    {
        if (!processes.TryGetValue(pid, out var process) || process.State != ScriptProcessState.Running)
            return false;
        process.Storage[key] = value;
        return true;
    }

    public bool RemoveStorage(int pid, string key)
    {
        if (!processes.TryGetValue(pid, out var process) || process.State != ScriptProcessState.Running)
            return false;
        return process.Storage.Remove(key);
    }

    public bool ClearStorage(int pid)
    {
        if (!processes.TryGetValue(pid, out var process) || process.State != ScriptProcessState.Running)
            return false;
        process.Storage.Clear();
        return true;
    }

    public ImmutableDictionary<string, PersistedScriptValue>? GetStorageSnapshot(int pid)
    {
        if (!processes.TryGetValue(pid, out var process) || process.State != ScriptProcessState.Running)
            return null;

        var builder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
        foreach (var (key, value) in process.Storage)
            builder[key] = value;
        return builder.ToImmutable();
    }

    public ImmutableArray<PersistedScriptProcess> GetPendingRestarts() =>
        [.. pendingRestarts];

    public void AddPendingRestarts(IEnumerable<PersistedScriptProcess> records) =>
        pendingRestarts.AddRange(records);

    public ImmutableArray<PersistedScriptProcess> ClaimPendingRestarts()
    {
        var claimed = pendingRestarts.ToImmutableArray();
        pendingRestarts.Clear();
        return claimed;
    }

    public static ImmutableArray<PersistedScriptProcess> ValidateSnapshot(
        ImmutableArray<PersistedScriptProcess> records,
        Func<ServerId, bool> serverExists)
    {
        if (records.IsDefault)
            throw new ArgumentException("Save snapshot is missing script state.");

        var seenStorageIds = new HashSet<Guid>();
        var normalized = ImmutableArray.CreateBuilder<PersistedScriptProcess>(records.Length);
        foreach (var record in records)
        {
            if (!ScriptRestartValidation.TryValidate(
                    record,
                    serverExists,
                    seenStorageIds,
                    out var normalizedRecord,
                    out var error))
            {
                throw new ArgumentException(error);
            }

            normalized.Add(normalizedRecord);
        }

        return normalized.ToImmutable();
    }

    public ImmutableArray<PersistedScriptProcess> CapturePersistableProcesses()
    {
        var running = processes.Values
            .Where(process => process.State == ScriptProcessState.Running)
            .ToArray();
        var runningPids = running.Select(process => process.Pid).ToHashSet();
        var builder = ImmutableArray.CreateBuilder<PersistedScriptProcess>();
        foreach (var process in running
                     .Where(process => !process.AncestorPids.Any(runningPids.Contains))
                     .OrderBy(process => process.Pid))
        {
            var storageBuilder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
            foreach (var (key, value) in process.Storage)
                storageBuilder[key] = value;
            builder.Add(new PersistedScriptProcess(
                process.HostServerId,
                process.Filename,
                process.Args,
                process.Threads)
            {
                StorageId = process.StorageId,
                Storage = storageBuilder.ToImmutable()
            });
        }

        return builder.ToImmutable();
    }
}
