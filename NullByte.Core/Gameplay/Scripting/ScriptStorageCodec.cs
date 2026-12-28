using System.Collections;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

/// <summary>
/// Normalizes script storage objects into <see cref="PersistedScriptValue"/> values, validates
/// persisted values and converts them back into fresh script object graphs.
/// </summary>
public static class ScriptStorageCodec
{
    public const int MaxDepth = 32;

    public static bool TryNormalize(object? value, out PersistedScriptValue normalized, out string error)
    {
        try
        {
            normalized = NormalizeValue(value, depth: 0, new HashSet<object>(ReferenceEqualityComparer.Instance));
            error = string.Empty;
            return true;
        }
        catch (StorageValueException exception)
        {
            normalized = PersistedScriptValue.Null;
            error = exception.Message;
            return false;
        }
    }

    public static bool TryValidate(
        PersistedScriptValue? value,
        out PersistedScriptValue normalized,
        out string error)
    {
        try
        {
            normalized = ValidateAndClone(value, depth: 0);
            error = string.Empty;
            return true;
        }
        catch (StorageValueException exception)
        {
            normalized = PersistedScriptValue.Null;
            error = exception.Message;
            return false;
        }
    }

    public static bool TryValidate(PersistedScriptValue? value, out string error) =>
        TryValidate(value, out _, out error);

    public static bool TryToObject(PersistedScriptValue? value, out object? result, out string error)
    {
        if (!TryValidate(value, out var normalized, out error))
        {
            result = null;
            return false;
        }

        result = ToObjectCore(normalized);
        return true;
    }

    private static PersistedScriptValue NormalizeValue(
        object? value,
        int depth,
        HashSet<object> ancestors)
    {
        if (depth > MaxDepth)
            throw InvalidValue("The value is nested too deeply to store.");

        switch (value)
        {
            case null:
                return PersistedScriptValue.Null;
            case string text:
                return new PersistedScriptValue.TextValue(text);
            case bool boolean:
                return new PersistedScriptValue.BoolValue(boolean);
            case byte number:
                return new PersistedScriptValue.Int32Value(number);
            case sbyte number:
                return new PersistedScriptValue.Int32Value(number);
            case short number:
                return new PersistedScriptValue.Int32Value(number);
            case ushort number:
                return new PersistedScriptValue.Int32Value(number);
            case int number:
                return new PersistedScriptValue.Int32Value(number);
            case uint number:
                return number <= int.MaxValue
                    ? new PersistedScriptValue.Int32Value((int)number)
                    : new PersistedScriptValue.Int64Value(number);
            case long number:
                return new PersistedScriptValue.Int64Value(number);
            case ulong number:
                if (number > long.MaxValue)
                    throw InvalidValue("The value is outside the range that can be stored.");
                return number <= int.MaxValue
                    ? new PersistedScriptValue.Int32Value((int)number)
                    : new PersistedScriptValue.Int64Value((long)number);
            case float number:
                return new PersistedScriptValue.RealValue(Finite((double)number));
            case double number:
                return new PersistedScriptValue.RealValue(Finite(number));
            case decimal number:
                return new PersistedScriptValue.RealValue(Finite((double)number));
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
        object value,
        int depth,
        HashSet<object> ancestors,
        out PersistedScriptValue normalized)
    {
        var dictionaryInterface = value.GetType().GetInterfaces()
            .Append(value.GetType())
            .FirstOrDefault(type =>
                type.IsGenericType &&
                (type.GetGenericTypeDefinition() == typeof(IDictionary<,>) ||
                 type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)));

        if (dictionaryInterface is null)
        {
            normalized = PersistedScriptValue.Null;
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
            var builder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (entry is null)
                    throw InvalidValue("A nested dictionary entry cannot be null.");

                var entryType = entry.GetType();
                var key = entryType.GetProperty("Key")?.GetValue(entry) as string;
                if (key is null)
                    throw InvalidValue("A nested dictionary key must not be null.");

                var itemValue = entryType.GetProperty("Value")?.GetValue(entry);
                builder[key] = NormalizeValue(itemValue, depth + 1, ancestors);
            }

            normalized = new PersistedScriptValue.MapValue(builder.ToImmutable());
            return true;
        }
        finally
        {
            ancestors.Remove(value);
        }
    }

    private static PersistedScriptValue NormalizeMap(
        IEnumerable<KeyValuePair<string, object?>> map,
        int depth,
        HashSet<object> ancestors)
    {
        if (!ancestors.Add(map))
            throw InvalidValue("The value contains a cycle and cannot be stored.");

        try
        {
            var builder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
            foreach (var (key, itemValue) in map)
            {
                if (key is null)
                    throw InvalidValue("A nested dictionary key must not be null.");
                builder[key] = NormalizeValue(itemValue, depth + 1, ancestors);
            }

            return new PersistedScriptValue.MapValue(builder.ToImmutable());
        }
        finally
        {
            ancestors.Remove(map);
        }
    }

    private static PersistedScriptValue NormalizeMap(
        IDictionary map,
        int depth,
        HashSet<object> ancestors)
    {
        if (!ancestors.Add(map))
            throw InvalidValue("The value contains a cycle and cannot be stored.");

        try
        {
            var builder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
            foreach (DictionaryEntry entry in map)
            {
                if (entry.Key is not string key)
                    throw InvalidValue("A nested dictionary key must be text.");
                builder[key] = NormalizeValue(entry.Value, depth + 1, ancestors);
            }

            return new PersistedScriptValue.MapValue(builder.ToImmutable());
        }
        finally
        {
            ancestors.Remove(map);
        }
    }

    private static PersistedScriptValue NormalizeSequence(
        IEnumerable sequence,
        int depth,
        HashSet<object> ancestors)
    {
        if (!ancestors.Add(sequence))
            throw InvalidValue("The value contains a cycle and cannot be stored.");

        try
        {
            var builder = ImmutableArray.CreateBuilder<PersistedScriptValue>();
            foreach (var item in sequence)
                builder.Add(NormalizeValue(item, depth + 1, ancestors));
            return new PersistedScriptValue.ListValue(builder.ToImmutable());
        }
        finally
        {
            ancestors.Remove(sequence);
        }
    }

    private static PersistedScriptValue ValidateAndClone(PersistedScriptValue? value, int depth)
    {
        if (depth > MaxDepth)
            throw InvalidValue("The value is nested too deeply to store.");
        if (value is null)
            throw InvalidValue("A persisted storage value cannot be null; use the explicit null value instead.");

        switch (value)
        {
            case PersistedScriptValue.NullValue:
                return PersistedScriptValue.Null;
            case PersistedScriptValue.BoolValue boolean:
                return new PersistedScriptValue.BoolValue(boolean.Value);
            case PersistedScriptValue.Int32Value integer:
                return new PersistedScriptValue.Int32Value(integer.Value);
            case PersistedScriptValue.Int64Value longInteger:
                return new PersistedScriptValue.Int64Value(longInteger.Value);
            case PersistedScriptValue.RealValue real:
                return new PersistedScriptValue.RealValue(Finite(real.Value));
            case PersistedScriptValue.TextValue text:
                if (text.Value is null)
                    throw InvalidValue("A persisted text value cannot be null.");
                return new PersistedScriptValue.TextValue(text.Value);
            case PersistedScriptValue.ListValue list:
                if (list.Items.IsDefaultOrEmpty)
                    return new PersistedScriptValue.ListValue([]);

                var itemBuilder = ImmutableArray.CreateBuilder<PersistedScriptValue>(list.Items.Length);
                foreach (var item in list.Items)
                    itemBuilder.Add(ValidateAndClone(item, depth + 1));
                return new PersistedScriptValue.ListValue(itemBuilder.ToImmutable());
            case PersistedScriptValue.MapValue map:
                if (map.Entries is null)
                    throw InvalidValue("A persisted storage map must have initialized entries.");
                if (map.Entries.Count == 0)
                    return new PersistedScriptValue.MapValue(
                        ImmutableDictionary<string, PersistedScriptValue>.Empty.WithComparers(StringComparer.Ordinal));

                var mapBuilder = ImmutableDictionary.CreateBuilder<string, PersistedScriptValue>(StringComparer.Ordinal);
                foreach (var (key, entryValue) in map.Entries)
                {
                    if (key is null)
                        throw InvalidValue("A nested dictionary key must not be null.");
                    mapBuilder[key] = ValidateAndClone(entryValue, depth + 1);
                }

                return new PersistedScriptValue.MapValue(mapBuilder.ToImmutable());
            default:
                throw InvalidValue("The persisted storage value has an unsupported type.");
        }
    }

    private static object? ToObjectCore(PersistedScriptValue value) => value switch
    {
        PersistedScriptValue.NullValue => null,
        PersistedScriptValue.BoolValue boolean => boolean.Value,
        PersistedScriptValue.Int32Value integer => integer.Value,
        PersistedScriptValue.Int64Value longInteger => longInteger.Value,
        PersistedScriptValue.RealValue real => real.Value,
        PersistedScriptValue.TextValue text => text.Value,
        PersistedScriptValue.ListValue list => list.Items.IsDefaultOrEmpty
            ? new List<object?>()
            : list.Items.Select(ToObjectCore).ToList(),
        PersistedScriptValue.MapValue map => map.Entries is null
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            : map.Entries.ToDictionary(
                pair => pair.Key,
                pair => ToObjectCore(pair.Value),
                StringComparer.Ordinal),
        _ => throw new InvalidOperationException("Validated persisted storage values always have a supported type.")
    };

    private static double Finite(double value) =>
        double.IsFinite(value)
            ? value
            : throw InvalidValue("Only finite numbers can be stored.");

    private static StorageValueException InvalidValue(string message) => new(message);

    private sealed class StorageValueException(string message) : Exception(message);
}
