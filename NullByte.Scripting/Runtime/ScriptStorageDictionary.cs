using NullByte.Core.Scripting;
using NullByte.ScriptApi;
using System.Collections;
using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;

namespace NullByte.Scripting.Runtime;

/// <summary>
/// The process-local <c>nb.Storage</c> dictionary. Thread-safe: a script, its
/// fire-and-forget tasks and save capture can all reach it concurrently.
/// Values are normalized (and deep-cloned) on the way in and cloned on the way
/// out, so stored state can only change through this dictionary's own methods.
/// </summary>
internal sealed class ScriptStorageDictionary : IDictionary<string, object?>
{
    internal const int MaxDepth = 32;

    private readonly object gate = new();
    private readonly Dictionary<string, object?> entries = new(StringComparer.Ordinal);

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

            storage.entries[key] = NormalizeValue(FromPersistedValue(value));
        }

        return storage;
    }

    public object? this[string key]
    {
        get
        {
            ValidateKey(key);
            lock (gate)
            {
                if (entries.TryGetValue(key, out var value))
                    return Clone(value);
            }

            throw new KeyNotFoundException($"Storage key '{key}' was not found.");
        }

        set
        {
            ValidateKey(key);
            var normalized = NormalizeValue(value);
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
                return entries.Values.Select(Clone).ToArray();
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
        var normalized = NormalizeValue(value);
        lock (gate)
            entries.Add(key, normalized);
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
        lock (gate)
        {
            if (entries.TryGetValue(key, out var stored))
            {
                value = Clone(stored);
                return true;
            }
        }

        value = null;
        return false;
    }

    public void Add(KeyValuePair<string, object?> item)
    {
        ValidateKey(item.Key);
        var normalized = NormalizeValue(item.Value);
        lock (gate)
            entries.Add(item.Key, normalized);
    }

    public void Clear()
    {
        lock (gate)
            entries.Clear();
    }

    public bool Contains(KeyValuePair<string, object?> item)
    {
        ValidateKey(item.Key);
        lock (gate)
            return entries.TryGetValue(item.Key, out var stored) && ValuesEqual(stored, item.Value);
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
                array[arrayIndex++] = new KeyValuePair<string, object?>(key, Clone(value));
        }
    }

    public bool Remove(KeyValuePair<string, object?> item)
    {
        ValidateKey(item.Key);
        lock (gate)
        {
            return entries.TryGetValue(item.Key, out var stored) &&
                   ValuesEqual(stored, item.Value) &&
                   entries.Remove(item.Key);
        }
    }

    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        lock (gate)
        {
            return entries
                .Select(pair => new KeyValuePair<string, object?>(pair.Key, Clone(pair.Value)))
                .ToList()
                .GetEnumerator();
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    /// Deep-copy snapshot of the current contents in the Core persisted representation,
    /// for inclusion in the process's launch record. Safe to call while the script runs.
    /// </summary>
    public ImmutableDictionary<string, PersistedScriptValue> SnapshotPersisted()
    {
        lock (gate)
        {
            var builder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
            foreach (var (key, value) in entries)
                builder[key] = ToPersistedValue(value);
            return builder.ToImmutable();
        }
    }

    private static void ValidateKey(string? key)
    {
        if (string.IsNullOrEmpty(key))
            throw new ScriptApiException("invalid-storage-key", "A storage key must not be null or empty.");
    }

    private static object? NormalizeValue(object? value) =>
        Normalize(value, depth: 0, new HashSet<object>(ReferenceEqualityComparer.Instance));

    private static object? Normalize(object? value, int depth, HashSet<object> ancestors)
    {
        if (depth > MaxDepth)
            throw InvalidValue("The value is nested too deeply to store.");

        switch (value)
        {
            case null:
                return null;
            case string text:
                return text;
            case bool boolean:
                return boolean;
            case byte number:
                return (int)number;
            case sbyte number:
                return (int)number;
            case short number:
                return (int)number;
            case ushort number:
                return (int)number;
            case int number:
                return number;
            case uint number:
                if (number <= int.MaxValue)
                    return (int)number;
                return (long)number;
            case long number:
                return number;
            case ulong number:
                if (number > long.MaxValue)
                    throw InvalidValue("The value is outside the range that can be stored.");
                if (number <= int.MaxValue)
                    return (int)number;
                return (long)number;
            case float number:
                return Finite((double)number);
            case double number:
                return Finite(number);
            case decimal number:
                return Finite((double)number);
            case IDictionary<string, object?> map:
                return NormalizeMap(map, depth, ancestors);
            case IReadOnlyDictionary<string, object?> readOnlyMap:
                return NormalizeMap(readOnlyMap, depth, ancestors);
            case IDictionary map:
                return NormalizeMap(map, depth, ancestors);
            case object dictionary when TryNormalizeGenericDictionary(dictionary, depth, ancestors, out var normalized):
                return normalized;
            case IEnumerable sequence:
                return NormalizeSequence(sequence, depth, ancestors);
            default:
                throw InvalidValue(
                    $"Values of type '{value.GetType().Name}' cannot be stored. Store text, numbers, booleans, lists or dictionaries instead.");
        }
    }

    private static bool TryNormalizeGenericDictionary(
        object value, int depth, HashSet<object> ancestors, out object? normalized)
    {
        var dictionaryInterface = value.GetType().GetInterfaces()
            .Append(value.GetType())
            .FirstOrDefault(type =>
                type.IsGenericType &&
                (type.GetGenericTypeDefinition() == typeof(IDictionary<,>) ||
                 type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)));

        if (dictionaryInterface is null)
        {
            normalized = null;
            return false;
        }

        var arguments = dictionaryInterface.GetGenericArguments();
        if (arguments[0] != typeof(string))
            throw InvalidValue("A nested dictionary key must be text.");

        if (value is not IEnumerable entries)
            throw InvalidValue("A nested dictionary must be enumerable.");

        if (!ancestors.Add(value))
            throw InvalidValue("The value contains a cycle and cannot be stored.");

        try
        {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (entry is null)
                    throw InvalidValue("A nested dictionary entry cannot be null.");

                var entryType = entry.GetType();
                var key = entryType.GetProperty("Key")?.GetValue(entry) as string;
                if (key is null)
                    throw InvalidValue("A nested dictionary key must not be null.");

                var itemValue = entryType.GetProperty("Value")?.GetValue(entry);
                result[key] = Normalize(itemValue, depth + 1, ancestors);
            }

            normalized = result;
            return true;
        }
        finally
        {
            ancestors.Remove(value);
        }
    }

    private static object NormalizeMap(
        IEnumerable<KeyValuePair<string, object?>> map, int depth, HashSet<object> ancestors)
    {
        if (!ancestors.Add(map))
            throw InvalidValue("The value contains a cycle and cannot be stored.");
        try
        {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (var (key, itemValue) in map)
            {
                if (key is null)
                    throw InvalidValue("A nested dictionary key must not be null.");
                result[key] = Normalize(itemValue, depth + 1, ancestors);
            }

            return result;
        }
        finally
        {
            ancestors.Remove(map);
        }
    }

    private static object NormalizeMap(IDictionary map, int depth, HashSet<object> ancestors)
    {
        if (!ancestors.Add(map))
            throw InvalidValue("The value contains a cycle and cannot be stored.");
        try
        {
            var result = new Dictionary<string, object?>(StringComparer.Ordinal);
            foreach (DictionaryEntry entry in map)
            {
                if (entry.Key is not string key)
                    throw InvalidValue("A nested dictionary key must be text.");
                result[key] = Normalize(entry.Value, depth + 1, ancestors);
            }

            return result;
        }
        finally
        {
            ancestors.Remove(map);
        }
    }

    private static object NormalizeSequence(IEnumerable sequence, int depth, HashSet<object> ancestors)
    {
        if (!ancestors.Add(sequence))
            throw InvalidValue("The value contains a cycle and cannot be stored.");
        try
        {
            var result = new List<object?>();
            foreach (var item in sequence)
                result.Add(Normalize(item, depth + 1, ancestors));
            return result;
        }
        finally
        {
            ancestors.Remove(sequence);
        }
    }

    private static double Finite(double value) =>
        double.IsFinite(value)
            ? value
            : throw InvalidValue("Only finite numbers can be stored.");

    private static ScriptApiException InvalidKey(string message) =>
        new("invalid-storage-key", message);

    private static ScriptApiException InvalidValue(string message) =>
        new("invalid-storage-value", message);

    private static object? Clone(object? value) => value switch
    {
        null => null,
        List<object?> list => list.Select(Clone).ToList(),
        Dictionary<string, object?> map =>
            map.ToDictionary(pair => pair.Key, pair => Clone(pair.Value), StringComparer.Ordinal),
        _ => value
    };

    private static bool ValuesEqual(object? stored, object? candidate)
    {
        // The candidate is compared in normalized form, so nb.Storage["n"] = 1 then
        // Contains(new("n", 1)) behaves as a script author would expect.
        object? normalized;
        try
        {
            normalized = NormalizeValue(candidate);
        }
        catch (ScriptApiException)
        {
            return false;
        }

        return DeepEquals(stored, normalized);
    }

    private static bool DeepEquals(object? left, object? right) => (left, right) switch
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

    private static PersistedScriptValue ToPersistedValue(object? value) => value switch
    {
        null => PersistedScriptValue.Null,
        string text => new PersistedScriptValue.TextValue(text),
        bool boolean => new PersistedScriptValue.BoolValue(boolean),
        int number => new PersistedScriptValue.Int32Value(number),
        long number => new PersistedScriptValue.Int64Value(number),
        double number => new PersistedScriptValue.RealValue(number),
        List<object?> list => new PersistedScriptValue.ListValue(
            list.Select(ToPersistedValue).ToImmutableArray()),
        Dictionary<string, object?> map => new PersistedScriptValue.MapValue(
            map.Select(pair => KeyValuePair.Create(pair.Key, ToPersistedValue(pair.Value)))
               .ToImmutableDictionary(StringComparer.Ordinal)),
        _ => throw new InvalidOperationException(
            $"Stored values are normalized before they are kept, so '{value.GetType().Name}' should never reach persistence.")
    };

    private static object? FromPersistedValue(PersistedScriptValue? value) => value switch
    {
        null => throw InvalidValue("A persisted storage value cannot be null; use the explicit null value instead."),
        PersistedScriptValue.NullValue => null,
        PersistedScriptValue.BoolValue boolean => boolean.Value,
        PersistedScriptValue.Int32Value integer => integer.Value,
        PersistedScriptValue.Int64Value longInteger => longInteger.Value,
        PersistedScriptValue.RealValue real => real.Value,
        PersistedScriptValue.TextValue text => text.Value,
        PersistedScriptValue.ListValue list => list.Items.IsDefaultOrEmpty
            ? new List<object?>()
            : list.Items.Select(FromPersistedValue).ToList(),
        PersistedScriptValue.MapValue map => map.Entries is null
            ? throw InvalidValue("A persisted storage map must have initialized entries.")
            : map.Entries.Count == 0
                ? new Dictionary<string, object?>(StringComparer.Ordinal)
                : map.Entries.ToDictionary(
                    pair => pair.Key, pair => FromPersistedValue(pair.Value), StringComparer.Ordinal),
        _ => throw InvalidValue("The persisted storage value has an unsupported type.")
    };
}
