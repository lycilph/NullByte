using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

internal static class ScriptHandlers
{
    public static CommandResult<bool> Handle(
        RecordScriptStartedCommand command,
        Actor actor,
        IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname) ||
            string.IsNullOrWhiteSpace(command.Filename) ||
            command.Threads <= 0 ||
            !double.IsFinite(command.RamCost) ||
            command.RamCost < 0d ||
            command.ProcessId < 0)
        {
            return CommandResult<bool>.Rejected("script-start-invalid", "The script start details are invalid.");
        }

        context.Emit(new ScriptStarted(
            command.ProcessId,
            command.Hostname.Trim(),
            command.Filename.Trim(),
            command.Threads,
            command.RamCost));
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<int> Handle(
        StartScriptProcessCommand command,
        Actor actor,
        IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<int>.Rejected("server-not-found", "A host server hostname is required.");

        var server = context.Network.Find(command.Hostname);
        if (server is null)
        {
            return CommandResult<int>.Rejected(
                "server-not-found",
                $"Server '{command.Hostname.Trim()}' does not exist.");
        }

        if (!context.Player.HasDiscovered(server.Id))
        {
            return CommandResult<int>.Rejected(
                "server-not-discovered",
                $"Server '{server.Hostname}' has not been discovered.");
        }

        if (!server.HasRootAccess)
        {
            return CommandResult<int>.Rejected(
                "root-access-required",
                $"You do not have root access on {server.Hostname}.");
        }

        if (command.Filename is null ||
            !VirtualPath.TryNormalizeFile(command.Filename, out var filename, out _) ||
            !context.Files.FileExists(server.Id, filename))
        {
            return CommandResult<int>.Rejected(
                "file-not-found",
                $"Script file not found: {command.Filename}");
        }

        var args = command.Args.IsDefault ? ImmutableArray<string>.Empty : command.Args;
        if (args.Any(argument => argument is null))
            return CommandResult<int>.Rejected("invalid-arguments", "Script arguments cannot contain null values.");

        if (command.Threads < 1)
            return CommandResult<int>.Rejected("invalid-threads", "Thread count must be at least 1.");

        if (!double.IsFinite(command.RamCost) || command.RamCost < 0d)
        {
            return CommandResult<int>.Rejected(
                "invalid-ram-cost",
                "Script RAM cost must be finite and non-negative.");
        }

        var available = server.RamGb - context.Scripts.GetUsedRam(server.Id);
        if (command.RamCost > available)
        {
            return CommandResult<int>.Rejected(
                "script-ram-exceeded",
                $"Not enough RAM on {server.Hostname}. Required: {command.RamCost:F2} GB. Available: {Math.Max(0d, available):F2} GB.");
        }

        var ancestors = command.AncestorPids.IsDefault ? ImmutableArray<int>.Empty : command.AncestorPids;
        if (ancestors.Any(pid => pid <= 0))
        {
            return CommandResult<int>.Rejected(
                "invalid-arguments",
                "Ancestor process IDs must be positive.");
        }

        var storageBuilder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
        if (command.Storage is not null)
        {
            foreach (var (key, value) in command.Storage)
            {
                if (string.IsNullOrEmpty(key))
                {
                    return CommandResult<int>.Rejected(
                        "invalid-storage-key",
                        "A storage key must not be null or empty.");
                }

                if (!ScriptStorageCodec.TryValidate(value, out var normalizedValue, out var error))
                    return CommandResult<int>.Rejected("invalid-storage-value", error);
                storageBuilder[key] = normalizedValue;
            }
        }

        var process = context.Scripts.AddProcess(
            server.Id,
            filename,
            args,
            command.Threads,
            command.RamCost,
            ancestors,
            command.StorageId,
            storageBuilder.ToImmutable());

        context.Emit(new ScriptStarted(
            process.Pid,
            server.Hostname,
            process.Filename,
            process.Threads,
            process.RamCost));
        return CommandResult<int>.Success(process.Pid);
    }

    public static CommandResult<ScriptProcessInfo> Handle(
        CompleteScriptProcessCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!Enum.IsDefined(command.Outcome) || command.Outcome == ScriptProcessState.Running)
        {
            return CommandResult<ScriptProcessInfo>.Rejected(
                "invalid-script-state",
                "A completed script process must have a terminal state.");
        }

        var process = context.Scripts.Find(command.Pid);
        if (process is null)
        {
            return CommandResult<ScriptProcessInfo>.Rejected(
                "script-process-not-found",
                $"No active script process with PID {command.Pid} exists.");
        }

        if (process.State is not (ScriptProcessState.Running or ScriptProcessState.Killed))
        {
            return CommandResult<ScriptProcessInfo>.Rejected(
                "invalid-script-state",
                $"Script process {command.Pid} is not active.");
        }

        process.State = process.State == ScriptProcessState.Killed
            ? ScriptProcessState.Killed
            : command.Outcome;
        process.Storage.Clear();
        var info = ToInfo(process, context);
        context.Scripts.RemoveProcess(command.Pid);
        return CommandResult<ScriptProcessInfo>.Success(info);
    }

    public static CommandResult<bool> Handle(
        KillScriptProcessCommand command,
        Actor actor,
        IGameContext context)
    {
        if (command.Pid <= 0)
            return CommandResult<bool>.Success(false);

        var process = context.Scripts.Find(command.Pid);
        if (process is null || process.State != ScriptProcessState.Running)
        {
            return CommandResult<bool>.Success(false);
        }

        process.State = ScriptProcessState.Killed;
        process.Storage.Clear();
        context.Emit(new ScriptKillRequested([command.Pid]));
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<int> Handle(
        KillAllScriptProcessesCommand command,
        Actor actor,
        IGameContext context)
    {
        var killed = context.Scripts.MarkAllRunningKilled();
        if (!killed.IsEmpty)
            context.Emit(new ScriptKillRequested(killed));
        return CommandResult<int>.Success(killed.Length);
    }

    public static CommandResult<bool> Handle(
        SetScriptStorageCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!TryGetStorageProcess(context, command.Pid, actor, out var process, out var rejection))
            return CommandResult<bool>.Rejected(rejection!.Value.Code, rejection.Value.Message);

        if (string.IsNullOrEmpty(command.Key))
            return CommandResult<bool>.Rejected("invalid-storage-key", "A storage key must not be null or empty.");

        if (!ScriptStorageCodec.TryValidate(command.Value, out var normalizedValue, out var error))
            return CommandResult<bool>.Rejected("invalid-storage-value", error);

        process!.Storage[command.Key] = normalizedValue;
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<bool> Handle(
        RemoveScriptStorageCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!TryGetStorageProcess(context, command.Pid, actor, out var process, out var rejection))
            return CommandResult<bool>.Rejected(rejection!.Value.Code, rejection.Value.Message);

        if (string.IsNullOrEmpty(command.Key))
            return CommandResult<bool>.Rejected("invalid-storage-key", "A storage key must not be null or empty.");

        return CommandResult<bool>.Success(process!.Storage.Remove(command.Key));
    }

    public static CommandResult<bool> Handle(
        ClearScriptStorageCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!TryGetStorageProcess(context, command.Pid, actor, out var process, out var rejection))
            return CommandResult<bool>.Rejected(rejection!.Value.Code, rejection.Value.Message);

        process!.Storage.Clear();
        return CommandResult<bool>.Success(true);
    }

    public static CommandResult<int> Handle(
        QueuePendingScriptRestartsCommand command,
        Actor actor,
        IGameContext context)
    {
        if (command.Records.IsDefault)
        {
            return CommandResult<int>.Rejected(
                "invalid-script-restart",
                "Pending script restart records are required.");
        }

        if (command.Records.Length == 0)
            return CommandResult<int>.Success(0);

        var seenStorageIds = context.Scripts.GetPendingRestarts()
            .Where(record => record.StorageId != Guid.Empty)
            .Select(record => record.StorageId)
            .ToHashSet();
        var normalized = new List<PersistedScriptProcess>(command.Records.Length);
        foreach (var record in command.Records)
        {
            if (!ScriptRestartValidation.TryValidate(
                    record,
                    serverId => context.Network.Find(serverId) is not null,
                    seenStorageIds,
                    out var normalizedRecord,
                    out var error))
            {
                return CommandResult<int>.Rejected("invalid-script-restart", error);
            }

            normalized.Add(normalizedRecord);
        }

        context.Scripts.AddPendingRestarts(normalized);
        return CommandResult<int>.Success(normalized.Count);
    }

    public static CommandResult<ImmutableArray<PersistedScriptProcess>> Handle(
        ClaimPendingScriptRestartsCommand command,
        Actor actor,
        IGameContext context) =>
        CommandResult<ImmutableArray<PersistedScriptProcess>>.Success(context.Scripts.ClaimPendingRestarts());

    public static ImmutableArray<ScriptProcessInfo> Handle(
        GetScriptProcessesQuery query,
        IGameContext context) =>
        context.Scripts.GetRunningProcesses(
            query.ServerId,
            serverId => context.Network.Find(serverId)?.Hostname ?? string.Empty);

    public static ScriptProcessInfo? Handle(
        GetScriptProcessQuery query,
        IGameContext context)
    {
        var process = context.Scripts.Find(query.Pid);
        return process is null ? null : ToInfo(process, context);
    }

    public static double Handle(GetServerUsedRamQuery query, IGameContext context) =>
        context.Scripts.GetUsedRam(query.ServerId);

    public static ImmutableDictionary<string, PersistedScriptValue>? Handle(
        GetScriptStorageQuery query,
        IGameContext context)
    {
        if (!ScriptActors.IsProcessActor(query.Actor, query.Pid))
            return null;
        return context.Scripts.GetStorageSnapshot(query.Pid);
    }

    public static ImmutableArray<PersistedScriptProcess> Handle(
        GetPendingScriptRestartsQuery query,
        IGameContext context) =>
        context.Scripts.GetPendingRestarts();

    private static bool TryGetStorageProcess(
        IGameContext context,
        int pid,
        Actor actor,
        out ScriptState.ScriptProcessRecord? process,
        out (string Code, string Message)? rejection)
    {
        process = null;
        rejection = null;
        if (!ScriptActors.IsProcessActor(actor, pid))
        {
            rejection = (
                "script-storage-forbidden",
                $"Actor '{actor.Id}' does not own script process {pid}.");
            return false;
        }

        var found = context.Scripts.Find(pid);
        if (found is null)
        {
            rejection = ("script-process-not-found", $"No active script process with PID {pid} exists.");
            return false;
        }

        if (found.State != ScriptProcessState.Running)
        {
            rejection = ("script-process-not-active", $"Script process {pid} is no longer running.");
            return false;
        }

        process = found;
        return true;
    }

    private static ScriptProcessInfo ToInfo(ScriptState.ScriptProcessRecord process, IGameContext context) =>
        process.ToInfo(context.Network.Find(process.HostServerId)?.Hostname ?? string.Empty);
}
