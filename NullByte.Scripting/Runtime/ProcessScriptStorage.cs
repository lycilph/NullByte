using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;
using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace NullByte.Scripting.Runtime;

/// <summary>
/// Core-owned process storage exposed as <c>nb.Storage</c> to a running file-backed script.
/// Every dictionary operation is a synchronous typed command/query on the game mailbox; calls
/// originate on the script execution thread, never on the game-owner loop.
/// </summary>
internal sealed class ProcessScriptStorage : IDictionary<string, object?>
{
    private readonly IGame game;
    private readonly int pid;
    private readonly Actor actor;
    private readonly CancellationToken cancellationToken;

    public ProcessScriptStorage(IGame game, int pid, Actor actor, CancellationToken cancellationToken)
    {
        this.game = game;
        this.pid = pid;
        this.actor = actor;
        this.cancellationToken = cancellationToken;
    }

    public object? this[string key]
    {
        get
        {
            ValidateKey(key);
            var snapshot = ReadSnapshot();
            if (!snapshot.TryGetValue(key, out var stored))
                throw new KeyNotFoundException($"Storage key '{key}' was not found.");
            return ConvertOrThrow(stored);
        }

        set
        {
            ValidateKey(key);
            var normalized = NormalizeOrThrow(value);
            Send(new SetScriptStorageCommand(pid, key, normalized), "The storage value could not be written.");
        }
    }

    public ICollection<string> Keys => ReadSnapshot().Keys.ToArray();

    public ICollection<object?> Values => ReadSnapshot().Values.Select(ConvertOrThrow).ToArray();

    public int Count => ReadSnapshot().Count;

    public bool IsReadOnly => false;

    public void Add(string key, object? value)
    {
        ValidateKey(key);
        var normalized = NormalizeOrThrow(value);
        var snapshot = ReadSnapshot();
        if (snapshot.ContainsKey(key))
            throw new ArgumentException($"An item with the same key has already been added. Key: {key}", nameof(key));
        Send(new SetScriptStorageCommand(pid, key, normalized), "The storage value could not be written.");
    }

    public bool ContainsKey(string key)
    {
        ValidateKey(key);
        return ReadSnapshot().ContainsKey(key);
    }

    public bool Remove(string key)
    {
        ValidateKey(key);
        return Send(new RemoveScriptStorageCommand(pid, key), "The storage value could not be removed.");
    }

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out object? value)
    {
        ValidateKey(key);
        var snapshot = ReadSnapshot();
        if (!snapshot.TryGetValue(key, out var stored))
        {
            value = null;
            return false;
        }

        value = ConvertOrThrow(stored);
        return true;
    }

    public void Add(KeyValuePair<string, object?> item) => Add(item.Key, item.Value);

    public void Clear() =>
        Send(new ClearScriptStorageCommand(pid), "The storage could not be cleared.");

    public bool Contains(KeyValuePair<string, object?> item)
    {
        ValidateKey(item.Key);
        var snapshot = ReadSnapshot();
        if (!snapshot.TryGetValue(item.Key, out var stored))
            return false;
        if (!ScriptStorageCodec.TryNormalize(item.Value, out var candidate, out _))
            return false;
        return ScriptStorageDictionary.Equivalent(stored, candidate);
    }

    public void CopyTo(KeyValuePair<string, object?>[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);
        var snapshot = ReadSnapshot();
        if (arrayIndex + snapshot.Count > array.Length)
            throw new ArgumentException("The destination array is too small.", nameof(array));
        foreach (var (key, stored) in snapshot)
            array[arrayIndex++] = new KeyValuePair<string, object?>(key, ConvertOrThrow(stored));
    }

    public bool Remove(KeyValuePair<string, object?> item)
    {
        ValidateKey(item.Key);
        var snapshot = ReadSnapshot();
        if (!snapshot.TryGetValue(item.Key, out var stored))
            return false;
        if (!ScriptStorageCodec.TryNormalize(item.Value, out var candidate, out _) ||
            !ScriptStorageDictionary.Equivalent(stored, candidate))
            return false;
        return Send(new RemoveScriptStorageCommand(pid, item.Key), "The storage value could not be removed.");
    }

    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        var snapshot = ReadSnapshot();
        return snapshot
            .Select(pair => new KeyValuePair<string, object?>(pair.Key, ConvertOrThrow(pair.Value)))
            .ToList()
            .GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private ImmutableDictionary<string, PersistedScriptValue> ReadSnapshot()
    {
        cancellationToken.ThrowIfCancellationRequested();
        var snapshot = game
            .QueryAsync(new GetScriptStorageQuery(pid, actor), cancellationToken)
            .GetAwaiter()
            .GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        return snapshot ?? throw new ScriptApiException(
            "script-process-not-active",
            $"Script process {pid} is no longer running.");
    }

    private TResult Send<TResult>(ICommand<TResult> command, string failureMessage)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = game
            .SendAsync(command, actor, cancellationToken)
            .GetAwaiter()
            .GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.IsSuccess)
        {
            throw new ScriptApiException(
                result.RejectionCode ?? "command-rejected",
                result.Message ?? failureMessage);
        }

        return result.Value!;
    }

    private static void ValidateKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
            throw new ScriptApiException("invalid-storage-key", "A storage key must not be null or empty.");
    }

    private static PersistedScriptValue NormalizeOrThrow(object? value) =>
        ScriptStorageCodec.TryNormalize(value, out var normalized, out var error)
            ? normalized
            : throw new ScriptApiException("invalid-storage-value", error);

    private static object? ConvertOrThrow(PersistedScriptValue value) =>
        ScriptStorageCodec.TryToObject(value, out var result, out var error)
            ? result
            : throw new ScriptApiException("invalid-storage-value", error);
}
