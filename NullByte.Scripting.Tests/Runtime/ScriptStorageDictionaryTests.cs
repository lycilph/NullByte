using NullByte.Core.Scripting;
using NullByte.ScriptApi;
using NullByte.Scripting.Runtime;
using System.Collections.Immutable;

namespace NullByte.Scripting.Tests.Runtime;

public sealed class ScriptStorageDictionaryTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(-5, -5)]
    [InlineData((byte)3, 3)]
    [InlineData(5L, 5L)]
    [InlineData(5000000000L, 5000000000L)]
    [InlineData(1.5, 1.5)]
    [InlineData("text", "text")]
    [InlineData(true, true)]
    public void Indexer_SetSupportedPrimitive_StoresNormalizedValue(object value, object expected)
    {
        var storage = new ScriptStorageDictionary();

        storage["key"] = value;

        Assert.Equal(expected, storage["key"]);
        Assert.IsType(expected.GetType(), storage["key"]);
    }

    [Fact]
    public void Indexer_SetDecimal_StoresDouble()
    {
        var storage = new ScriptStorageDictionary();

        storage["key"] = 2.5m;

        Assert.Equal(2.5, storage["key"]);
    }

    [Fact]
    public void Indexer_SetNestedValue_IsClonedOnSetAndOnRead()
    {
        var storage = new ScriptStorageDictionary();
        var items = new List<object?> { "a", 1 };
        var map = new Dictionary<string, object?> { ["items"] = items };

        storage["key"] = map;
        items.Add("mutated-after-set");
        map["items"] = new List<object?> { "replaced-after-set" };

        var nested = Assert.IsType<Dictionary<string, object?>>(storage["key"]);
        var storedItems = Assert.IsType<List<object?>>(nested["items"]);
        Assert.Equal(["a", 1], storedItems);

        storedItems.Add("mutated-after-read");
        var reread = Assert.IsType<Dictionary<string, object?>>(storage["key"]);
        Assert.Equal(["a", 1], Assert.IsType<List<object?>>(reread["items"]));
    }

    [Fact]
    public void Indexer_SetUnsupportedValue_ThrowsInvalidStorageValue()
    {
        var storage = new ScriptStorageDictionary();

        var exception = Assert.Throws<ScriptApiException>(() => storage["when"] = new DateTime(2026, 12, 13));

        Assert.Equal("invalid-storage-value", exception.Code);
        Assert.False(storage.ContainsKey("when"));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void Indexer_SetNonFiniteReal_ThrowsInvalidStorageValue(double value)
    {
        var storage = new ScriptStorageDictionary();

        var exception = Assert.Throws<ScriptApiException>(() => storage["key"] = value);

        Assert.Equal("invalid-storage-value", exception.Code);
    }

    [Fact]
    public void Indexer_SetCyclicValue_ThrowsInvalidStorageValue()
    {
        var storage = new ScriptStorageDictionary();
        var items = new List<object?>();
        items.Add(items);

        var exception = Assert.Throws<ScriptApiException>(() => storage["key"] = items);

        Assert.Equal("invalid-storage-value", exception.Code);
    }

    [Fact]
    public void Indexer_SetValueNestedBeyondMaxDepth_ThrowsInvalidStorageValue()
    {
        var storage = new ScriptStorageDictionary();
        object? value = "leaf";
        for (var depth = 0; depth <= ScriptStorageDictionary.MaxDepth + 2; depth++)
            value = new List<object?> { value };

        var exception = Assert.Throws<ScriptApiException>(() => storage["key"] = value);

        Assert.Equal("invalid-storage-value", exception.Code);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Indexer_SetNullOrEmptyKey_ThrowsInvalidStorageKey(string? key)
    {
        var storage = new ScriptStorageDictionary();

        var exception = Assert.Throws<ScriptApiException>(() => storage[key!] = 1);

        Assert.Equal("invalid-storage-key", exception.Code);
    }

    [Fact]
    public void TryGetValue_MissingKey_ReturnsFalse()
    {
        var storage = new ScriptStorageDictionary();

        Assert.False(storage.TryGetValue("missing", out var value));
        Assert.Null(value);
    }

    [Fact]
    public void SnapshotPersisted_NormalizedValues_ConvertToPersistedValues()
    {
        var storage = new ScriptStorageDictionary();
        storage["target"] = "n00dles";
        storage["count"] = 3;
        storage["big"] = 5000000000L;
        storage["items"] = new List<object?> { "a", 2.5, null };

        var persisted = storage.SnapshotPersisted();

        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), persisted["target"]);
        Assert.Equal(new PersistedScriptValue.Int32Value(3), persisted["count"]);
        Assert.Equal(new PersistedScriptValue.Int64Value(5000000000L), persisted["big"]);
        var items = Assert.IsType<PersistedScriptValue.ListValue>(persisted["items"]);
        Assert.Equal(
            [
                new PersistedScriptValue.TextValue("a"),
                new PersistedScriptValue.RealValue(2.5),
                PersistedScriptValue.Null
            ],
            items.Items.ToArray());
    }

    [Fact]
    public void FromPersisted_RoundTripsThroughSnapshotPersisted()
    {
        var storage = new ScriptStorageDictionary();
        storage["target"] = "n00dles";
        storage["count"] = 3;
        storage["big"] = 5000000000L;
        storage["nested"] = new Dictionary<string, object?> { ["flag"] = true };

        var restored = ScriptStorageDictionary.FromPersisted(storage.SnapshotPersisted());

        Assert.Equal("n00dles", restored["target"]);
        Assert.Equal(3, restored["count"]);
        Assert.Equal(5000000000L, restored["big"]);
        var nested = Assert.IsType<Dictionary<string, object?>>(restored["nested"]);
        Assert.Equal(true, nested["flag"]);
    }

    [Fact]
    public void SnapshotAndRestore_StoredNumericTypes_CanBeCastBackToTheStoredType()
    {
        // Regression: a script storing an int counter (iteration++) and reading it back with
        // (int)value after a reload must not get an Int64 back — unboxing requires the exact type.
        var storage = new ScriptStorageDictionary();
        storage["iteration"] = 41;
        storage["total"] = 41L;
        storage["ratio"] = 2.0;

        var restored = ScriptStorageDictionary.FromPersisted(storage.SnapshotPersisted());

        Assert.Equal(41, (int)restored["iteration"]!);
        Assert.Equal(41L, (long)restored["total"]!);
        Assert.Equal(2.0, (double)restored["ratio"]!);
    }


    [Fact]
    public void Indexer_SetGenericOnlyReadOnlyDictionary_NormalizesItsEntries()
    {
        var storage = new ScriptStorageDictionary();
        IReadOnlyDictionary<string, int> value = new GenericOnlyIntDictionary(
            ImmutableDictionary<string, int>.Empty.Add("answer", 42));

        storage["map"] = value;

        var restored = Assert.IsType<Dictionary<string, object?>>(storage["map"]);
        Assert.Equal(42, restored["answer"]);
    }

    [Fact]
    public void FromPersisted_ValueNestedBeyondMaxDepth_ThrowsInvalidStorageValue()
    {
        PersistedScriptValue value = new PersistedScriptValue.TextValue("leaf");
        for (var depth = 0; depth <= ScriptStorageDictionary.MaxDepth + 2; depth++)
            value = new PersistedScriptValue.ListValue([value]);

        var persisted = ImmutableDictionary<string, PersistedScriptValue>.Empty.Add("deep", value);

        var exception = Assert.Throws<ScriptApiException>(() => ScriptStorageDictionary.FromPersisted(persisted));

        Assert.Equal("invalid-storage-value", exception.Code);
    }

    [Fact]
    public void FromPersisted_NonFiniteReal_ThrowsInvalidStorageValue()
    {
        var persisted = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("invalid", new PersistedScriptValue.RealValue(double.NaN));

        var exception = Assert.Throws<ScriptApiException>(() => ScriptStorageDictionary.FromPersisted(persisted));

        Assert.Equal("invalid-storage-value", exception.Code);
    }

    private sealed class GenericOnlyIntDictionary(IReadOnlyDictionary<string, int> values)
        : IReadOnlyDictionary<string, int>
    {
        public int this[string key] => values[key];
        public IEnumerable<string> Keys => values.Keys;
        public IEnumerable<int> Values => values.Values;
        public int Count => values.Count;
        public bool ContainsKey(string key) => values.ContainsKey(key);
        public bool TryGetValue(string key, out int value) => values.TryGetValue(key, out value);
        public IEnumerator<KeyValuePair<string, int>> GetEnumerator() => values.GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }


    [Fact]
    public void Indexer_SetInvalidNestedValue_DoesNotReplaceExistingValue()
    {
        var storage = new ScriptStorageDictionary();
        storage["key"] = "original";
        var cyclic = new List<object?>();
        cyclic.Add(cyclic);

        var exception = Assert.Throws<ScriptApiException>(() => storage["key"] = cyclic);

        Assert.Equal("invalid-storage-value", exception.Code);
        Assert.Equal("original", storage["key"]);
    }

    [Fact]
    public void FromPersisted_MapWithUninitializedEntries_ThrowsInvalidStorageValue()
    {
        var persistedMap = new PersistedScriptValue.MapValue(null!);
        var persisted = ImmutableDictionary<string, PersistedScriptValue>.Empty.Add("map", persistedMap);

        var exception = Assert.Throws<ScriptApiException>(() => ScriptStorageDictionary.FromPersisted(persisted));

        Assert.Equal("invalid-storage-value", exception.Code);
    }

    [Fact]
    public void FromPersisted_NullOrEmpty_ReturnsEmptyStorage()
    {
        Assert.Empty(ScriptStorageDictionary.FromPersisted(null));
        Assert.Empty(ScriptStorageDictionary.FromPersisted(ImmutableDictionary<string, PersistedScriptValue>.Empty));
    }
}
