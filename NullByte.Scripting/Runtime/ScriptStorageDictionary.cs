using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;
using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace NullByte.Scripting.Runtime;

/// <summary>
/// In-memory, normalized process storage used by ephemeral source runs (and available to
/// tests). File-backed processes use the Core-owned storage instead.
/// </summary>
internal sealed class ScriptStorageDictionary : IDictionary<string, object?>
{
    internal const int MaxDepth = ScriptStorageCodec.MaxDepth;

    private readonly object gate = new();
    private readonly Dictionary<string, PersistedScriptValue> entries = new(StringComparer.Ordinal);

    public static ScriptStorageDictionary FromPersisted(
        ImmutableDictionary<string, PersistedScriptValue>? persisted)
    {
        var storage = new ScriptStorageDictionary();
        if (persisted is null || persisted.Count == 0)
            return storage;

        foreach (var (key, value) in persisted)
        {
            if (string.IsNullOrEmpty(key))
                throw InvalidKey("A persisted storage key must not be null or empty.");
            storage.entries[key] = ConvertToPersisted(value);
        }

        return storage;
    }

    public object? this[string key]
    {
        get
        {
            ValidateKey(key);
            PersistedScriptValue value;
            lock (gate)
            {
                if (entries.TryGetValue(key, out var found))
                    value = found;
                else
                    throw new KeyNotFoundException($"Storage key '{key}' was not found.");
            }

            return ConvertToObject(value);
        }

        set
        {
            ValidateKey(key);
            var normalized = Normalize(value);
            lock (gate)
                entries[key] = normalized;
        }
    }

    public ICollection<string> Keys
    {
        get
        {
            lock (gate)
                return entries.Keys.ToArray();
        }
    }

    public ICollection<object?> Values
    {
        get
        {
            lock (gate)
                return entries.Values.Select(ConvertToObject).ToArray();
        }
    }

    public int Count
    {
        get
        {
            lock (gate)
                return entries.Count;
        }
    }

    public bool IsReadOnly => false;

    public void Add(string key, object? value)
    {
        ValidateKey(key);
        var normalized = Normalize(value);
        lock (gate)
        {
            if (entries.ContainsKey(key))
                throw new ArgumentException($"An item with the same key has already been added. Key: {key}", nameof(key));
            entries.Add(key, normalized);
        }
    }

    public bool ContainsKey(string key)
    {
        ValidateKey(key);
        lock (gate)
            return entries.ContainsKey(key);
    }

    public bool Remove(string key)
    {
        ValidateKey(key);
        lock (gate)
            return entries.Remove(key);
    }

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out object? value)
    {
        ValidateKey(key);
        PersistedScriptValue stored;
        lock (gate)
        {
            if (!entries.TryGetValue(key, out stored!))
            {
                value = null;
                return false;
            }
        }

        value = ConvertToObject(stored);
        return true;
    }

    public void Add(KeyValuePair<string, object?> item) => Add(item.Key, item.Value);

    public void Clear()
    {
        lock (gate)
            entries.Clear();
    }

    public bool Contains(KeyValuePair<string, object?> item)
    {
        ValidateKey(item.Key);
        PersistedScriptValue stored;
        lock (gate)
        {
            if (!entries.TryGetValue(item.Key, out stored!))
                return false;
        }

        if (!ScriptStorageCodec.TryNormalize(item.Value, out var candidate, out _))
            return false;

        return Equivalent(stored, candidate);
    }

    public void CopyTo(KeyValuePair<string, object?>[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);
        lock (gate)
        {
            if (arrayIndex + entries.Count > array.Length)
                throw new ArgumentException("The destination array is too small.", nameof(array));
            foreach (var (key, value) in entries)
                array[arrayIndex++] = new KeyValuePair<string, object?>(key, ConvertToObject(value));
        }
    }

    public bool Remove(KeyValuePair<string, object?> item)
    {
        ValidateKey(item.Key);
        PersistedScriptValue stored;
        lock (gate)
        {
            if (!entries.TryGetValue(item.Key, out stored!))
                return false;
            if (!ScriptStorageCodec.TryNormalize(item.Value, out var candidate, out _) ||
                !Equivalent(stored, candidate))
                return false;
            return entries.Remove(item.Key);
        }
    }

    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        lock (gate)
        {
            return entries
                .Select(pair => new KeyValuePair<string, object?>(pair.Key, ConvertToObject(pair.Value)))
                .ToList()
                .GetEnumerator();
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Deep-copy snapshot in Core's persisted representation.</summary>
    public ImmutableDictionary<string, PersistedScriptValue> SnapshotPersisted()
    {
        lock (gate)
        {
            var builder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
            foreach (var (key, value) in entries)
            {
                if (!ScriptStorageCodec.TryValidate(value, out var cloned, out _))
                    throw new InvalidOperationException("Stored values are always valid persisted values.");
                builder[key] = cloned;
            }

            return builder.ToImmutable();
        }
    }

    internal static PersistedScriptValue Normalize(object? value) =>
        ScriptStorageCodec.TryNormalize(value, out var normalized, out var error)
            ? normalized
            : throw InvalidValue(error);

    internal static PersistedScriptValue ConvertToPersisted(PersistedScriptValue? value)
    {
        if (!ScriptStorageCodec.TryValidate(value, out var normalized, out var error))
            throw InvalidValue(error);
        return normalized;
    }

    internal static object? ConvertToObject(PersistedScriptValue? value)
    {
        if (!ScriptStorageCodec.TryToObject(value, out var result, out var error))
            throw InvalidValue(error);
        return result;
    }

    internal static object? Clone(object? value) => ConvertToObject(Normalize(value));

    internal static bool Equivalent(PersistedScriptValue left, PersistedScriptValue right) =>
        DeepEquals(ConvertToObject(left), ConvertToObject(right));

    internal static bool DeepEquals(object? left, object? right) => (left, right) switch
    {
        (null, null) => true,
        (List<object?> leftList, List<object?> rightList) =>
            leftList.Count == rightList.Count &&
            leftList.Zip(rightList).All(pair => DeepEquals(pair.First, pair.Second)),
        (Dictionary<string, object?> leftMap, Dictionary<string, object?> rightMap) =>
            leftMap.Count == rightMap.Count &&
            leftMap.All(pair => rightMap.TryGetValue(pair.Key, out var rightValue) && DeepEquals(pair.Value, rightValue)),
        _ => Equals(left, right)
    };

    private static void ValidateKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
            throw InvalidKey("A storage key must not be null or empty.");
    }

    private static ScriptApiException InvalidKey(string message) =>
        new("invalid-storage-key", message);

    private static ScriptApiException InvalidValue(string message) =>
        new("invalid-storage-value", message);
}
