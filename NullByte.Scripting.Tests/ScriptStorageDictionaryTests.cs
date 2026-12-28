using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;
using NullByte.Scripting.Runtime;
using System.Collections.Immutable;

namespace NullByte.Scripting.Tests;

public sealed class ScriptStorageDictionaryTests
{
    [Theory]
    [InlineData(1, typeof(int))]
    [InlineData(-5, typeof(int))]
    [InlineData(5L, typeof(long))]
    [InlineData(5000000000L, typeof(long))]
    [InlineData(1.5, typeof(double))]
    [InlineData("text", typeof(string))]
    [InlineData(true, typeof(bool))]
    public void Indexer_SetSupportedPrimitive_StoresNormalizedType(object value, Type expectedType)
    {
        var storage = new ScriptStorageDictionary();

        storage["key"] = value;

        Assert.Equal(expectedType, storage["key"]!.GetType());
        Assert.Equal(value, storage["key"]);
    }

    [Fact]
    public void Indexer_SetDecimal_StoresDoubleAndNestedValuesClone()
    {
        var storage = new ScriptStorageDictionary();
        storage["ratio"] = 2.5m;
        var items = new List<object?> { "a", 1 };
        var map = new Dictionary<string, object?> { ["items"] = items };

        storage["map"] = map;
        items.Add("mutated-after-set");
        map["items"] = new List<object?> { "replaced" };

        Assert.Equal(2.5d, Assert.IsType<double>(storage["ratio"]));
        var stored = Assert.IsType<Dictionary<string, object?>>(storage["map"]);
        var storedItems = Assert.IsType<List<object?>>(stored["items"]);
        Assert.Equal(["a", 1], storedItems);
        storedItems.Add("mutated-after-read");
        var reread = Assert.IsType<Dictionary<string, object?>>(storage["map"]);
        Assert.Equal(["a", 1], Assert.IsType<List<object?>>(reread["items"]));
    }

    [Fact]
    public void Indexer_SetInvalidValues_ThrowsLegacyCodesWithoutMutation()
    {
        var storage = new ScriptStorageDictionary();
        storage["keep"] = "original";
        var cyclic = new List<object?>();
        cyclic.Add(cyclic);
        object? deep = "leaf";
        for (var depth = 0; depth <= ScriptStorageDictionary.MaxDepth + 1; depth++)
            deep = new List<object?> { deep };

        var unsupported = Assert.Throws<ScriptApiException>(() => storage["when"] = new DateTime(2026, 1, 1));
        var nan = Assert.Throws<ScriptApiException>(() => storage["ratio"] = double.NaN);
        var cycle = Assert.Throws<ScriptApiException>(() => storage["keep"] = cyclic);
        var tooDeep = Assert.Throws<ScriptApiException>(() => storage["keep"] = deep);

        Assert.Equal("invalid-storage-value", unsupported.Code);
        Assert.Equal("invalid-storage-value", nan.Code);
        Assert.Equal("invalid-storage-value", cycle.Code);
        Assert.Equal("invalid-storage-value", tooDeep.Code);
        Assert.Equal("original", storage["keep"]);
        Assert.False(storage.ContainsKey("when"));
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
    public void SnapshotPersisted_RoundTripsNormalizedTypes()
    {
        var storage = new ScriptStorageDictionary();
        storage["target"] = "n00dles";
        storage["count"] = 3;
        storage["big"] = 5000000000L;
        storage["items"] = new List<object?> { "a", 2.5, null };

        var persisted = storage.SnapshotPersisted();
        var restored = ScriptStorageDictionary.FromPersisted(persisted);

        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), persisted["target"]);
        Assert.Equal(new PersistedScriptValue.Int32Value(3), persisted["count"]);
        Assert.Equal(new PersistedScriptValue.Int64Value(5000000000L), persisted["big"]);
        Assert.Equal("n00dles", restored["target"]);
        Assert.Equal(3, Assert.IsType<int>(restored["count"]));
        Assert.Equal(5000000000L, Assert.IsType<long>(restored["big"]));
        Assert.Equal(
            ["a", 2.5, null],
            Assert.IsType<List<object?>>(restored["items"]));
    }

    [Fact]
    public void TryGetValue_AndIndexerMissing_UseDictionarySemantics()
    {
        var storage = new ScriptStorageDictionary();
        Assert.False(storage.TryGetValue("missing", out var value));
        Assert.Null(value);
        Assert.Throws<KeyNotFoundException>(() => _ = storage["missing"]);
    }
}
