using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

/// <summary>
/// One value of a script process's persisted storage.
/// The scripting runtime converts script objects to and from this immutable hierarchy;
/// Presentation maps it to the JSON save format. <see cref="RealValue"/> values must be finite.
/// </summary>
public abstract record PersistedScriptValue
{
    private protected PersistedScriptValue()
    {
    }

    /// <summary>The single null value.</summary>
    public static PersistedScriptValue Null { get; } = new NullValue();

    /// <summary>A null value.</summary>
    public sealed record NullValue : PersistedScriptValue;

    /// <summary>A boolean value.</summary>
    public sealed record BoolValue(bool Value) : PersistedScriptValue;

    /// <summary>A 32-bit integral value.</summary>
    public sealed record Int32Value(int Value) : PersistedScriptValue;

    /// <summary>A 64-bit integral value.</summary>
    public sealed record Int64Value(long Value) : PersistedScriptValue;

    /// <summary>A finite floating-point value.</summary>
    public sealed record RealValue(double Value) : PersistedScriptValue;

    /// <summary>A text value.</summary>
    public sealed record TextValue(string Value) : PersistedScriptValue;

    /// <summary>An ordered list of values.</summary>
    public sealed record ListValue(ImmutableArray<PersistedScriptValue> Items) : PersistedScriptValue;

    /// <summary>A map from case-sensitive keys to values.</summary>
    public sealed record MapValue(ImmutableDictionary<string, PersistedScriptValue> Entries) : PersistedScriptValue;
}
