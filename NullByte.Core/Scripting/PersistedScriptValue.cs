using System.Collections.Immutable;

namespace NullByte.Core.Scripting;

/// <summary>
/// One value of a script process's persisted storage (see <see cref="PersistedScriptProcess.Storage"/>).
/// The scripting host converts script objects to and from this hierarchy; Infrastructure maps it to
/// the JSON save format. <see cref="RealValue"/> values must be finite.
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

    /// <summary>
    /// A 32-bit integral value. Script <see cref="int"/> values (and smaller integral types) are
    /// stored this way and read back as <see cref="int"/>, so a script's <c>(int)value</c> unboxing
    /// cast keeps working after a reload.
    /// </summary>
    public sealed record Int32Value(int Value) : PersistedScriptValue;

    /// <summary>
    /// A 64-bit integral value. Script <see cref="long"/> values are stored this way and read back
    /// as <see cref="long"/>, so a script's <c>(long)value</c> unboxing cast keeps working after a reload.
    /// </summary>
    public sealed record Int64Value(long Value) : PersistedScriptValue;

    /// <summary>A finite floating-point value. Script floating-point numbers are stored as <see cref="double"/> and read back as <see cref="double"/>, including integral ones such as <c>2.0</c>.</summary>
    public sealed record RealValue(double Value) : PersistedScriptValue;

    /// <summary>A text value.</summary>
    public sealed record TextValue(string Value) : PersistedScriptValue;

    /// <summary>An ordered list of values.</summary>
    public sealed record ListValue(ImmutableArray<PersistedScriptValue> Items) : PersistedScriptValue;

    /// <summary>A map from case-sensitive keys to values.</summary>
    public sealed record MapValue(ImmutableDictionary<string, PersistedScriptValue> Entries) : PersistedScriptValue;
}
