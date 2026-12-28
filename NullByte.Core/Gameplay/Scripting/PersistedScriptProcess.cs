using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

/// <summary>
/// Launch description of a script process: host server, file, arguments, thread count and
/// process-local storage. Execution state (PID, locals, pending operations) is never part of it.
/// </summary>
public sealed record PersistedScriptProcess(
    ServerId HostServerId,
    string Filename,
    ImmutableArray<string> Args,
    int Threads)
{
    /// <summary>
    /// Stable identity of this process's storage bucket. <see cref="Guid.Empty"/> means the record
    /// has no identity yet; a restarted process then receives a fresh one.
    /// </summary>
    public Guid StorageId { get; init; }

    /// <summary>The process-local storage contents at capture time; empty by default.</summary>
    public ImmutableDictionary<string, PersistedScriptValue> Storage { get; init; } =
        ImmutableDictionary<string, PersistedScriptValue>.Empty;
}

/// <summary>
/// Shared validation and normalization for persisted script launch records. Used by the
/// in-memory pending-restart handshake and by snapshot validation/restore.
/// </summary>
internal static class ScriptRestartValidation
{
    public static bool TryValidate(
        PersistedScriptProcess? process,
        Func<ServerId, bool> serverExists,
        HashSet<Guid> seenStorageIds,
        out PersistedScriptProcess normalized,
        out string error)
    {
        normalized = null!;
        if (process is null)
        {
            error = "A script restart record cannot be null.";
            return false;
        }

        if (!process.HostServerId.IsValid || !serverExists(process.HostServerId))
        {
            error = $"Script restart record references unknown host server '{process.HostServerId}'.";
            return false;
        }

        if (process.Filename is null ||
            !VirtualPath.TryNormalizeFile(process.Filename, out var filename, out _) ||
            !string.Equals(filename, process.Filename, StringComparison.Ordinal))
        {
            error = $"Script restart record has invalid filename '{process.Filename}'.";
            return false;
        }

        if (process.Args.IsDefault)
        {
            error = $"Script restart record '{filename}' is missing arguments.";
            return false;
        }

        if (process.Args.Any(argument => argument is null))
        {
            error = $"Script restart record '{filename}' has a null argument.";
            return false;
        }

        if (process.Threads < 1)
        {
            error = $"Script restart record '{filename}' has an invalid thread count.";
            return false;
        }

        if (process.StorageId != Guid.Empty && !seenStorageIds.Add(process.StorageId))
        {
            error = $"Script restart records contain duplicate storage ID '{process.StorageId}'.";
            return false;
        }

        var storageBuilder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
        if (process.Storage is not null)
        {
            foreach (var (key, value) in process.Storage)
            {
                if (string.IsNullOrEmpty(key))
                {
                    error = $"Script restart record '{filename}' has an invalid storage key.";
                    return false;
                }

                if (!ScriptStorageCodec.TryValidate(value, out var normalizedValue, out var valueError))
                {
                    error = $"Script restart record '{filename}' has invalid storage value for '{key}': {valueError}";
                    return false;
                }

                storageBuilder[key] = normalizedValue;
            }
        }

        normalized = process with
        {
            Args = process.Args.ToImmutableArray(),
            Storage = storageBuilder.ToImmutable()
        };
        error = string.Empty;
        return true;
    }
}
