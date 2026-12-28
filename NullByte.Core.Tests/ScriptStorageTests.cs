using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class ScriptStorageTests
{
    private static GameEngine CreateEngine()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        return engine;
    }

    private static int StartProcess(GameEngine engine, double ramCost = 1.6d) =>
        TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", RamCost: ramCost),
            Actor.Terminal);

    private static ImmutableDictionary<string, PersistedScriptValue> GetStorage(GameEngine engine, int pid)
    {
        var storage = engine.ExecuteQuery(new GetScriptStorageQuery(pid, ScriptActors.ForProcess(pid)));
        Assert.NotNull(storage);
        return storage;
    }

    [Fact]
    public void StorageCommands_SetReadRemoveAndClearValues()
    {
        var engine = CreateEngine();
        var pid = StartProcess(engine);
        var actor = ScriptActors.ForProcess(pid);
        var nestedList = new PersistedScriptValue.ListValue(
        [
            new PersistedScriptValue.TextValue("a"),
            new PersistedScriptValue.Int32Value(2),
            PersistedScriptValue.Null
        ]);
        var nestedMap = new PersistedScriptValue.MapValue(
            ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("flag", new PersistedScriptValue.BoolValue(true))
                .Add("big", new PersistedScriptValue.Int64Value(5_000_000_000L))
                .Add("ratio", new PersistedScriptValue.RealValue(2.5)));

        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "null", PersistedScriptValue.Null),
            actor);
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "list", nestedList),
            actor);
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "map", nestedMap),
            actor);

        var storage = GetStorage(engine, pid);
        Assert.Equal(3, storage.Count);
        Assert.IsType<PersistedScriptValue.NullValue>(storage["null"]);
        Assert.True(ScriptStorageCodec.TryToObject(storage["list"], out var listObject, out _));
        Assert.Equal(["a", 2, null], Assert.IsType<List<object?>>(listObject));
        Assert.True(ScriptStorageCodec.TryToObject(storage["map"], out var mapObject, out _));
        var mapValues = Assert.IsType<Dictionary<string, object?>>(mapObject);
        Assert.Equal(true, mapValues["flag"]);
        Assert.Equal(5_000_000_000L, Assert.IsType<long>(mapValues["big"]));
        Assert.Equal(2.5, Assert.IsType<double>(mapValues["ratio"]));

        var removed = TestGame.ExecuteSuccess(engine, new RemoveScriptStorageCommand(pid, "list"), actor);
        var missing = TestGame.ExecuteSuccess(engine, new RemoveScriptStorageCommand(pid, "list"), actor);
        Assert.True(removed);
        Assert.False(missing);
        Assert.False(GetStorage(engine, pid).ContainsKey("list"));

        var cleared = TestGame.ExecuteSuccess(engine, new ClearScriptStorageCommand(pid), actor);
        Assert.True(cleared);
        Assert.Empty(GetStorage(engine, pid));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void StorageCommands_InvalidKey_RejectedWithoutMutation(string? key)
    {
        var engine = CreateEngine();
        var pid = StartProcess(engine);
        var actor = ScriptActors.ForProcess(pid);
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "keep", new PersistedScriptValue.TextValue("original")),
            actor);

        var set = engine.ExecuteCommand(
            new SetScriptStorageCommand(pid, key!, new PersistedScriptValue.Int32Value(1)),
            actor);
        var remove = engine.ExecuteCommand(new RemoveScriptStorageCommand(pid, key!), actor);

        Assert.Equal("invalid-storage-key", set.RejectionCode);
        Assert.Equal("invalid-storage-key", remove.RejectionCode);
        Assert.Equal(
            new PersistedScriptValue.TextValue("original"),
            GetStorage(engine, pid)["keep"]);
    }

    [Fact]
    public void StorageCommands_InvalidValues_RejectedWithoutMutation()
    {
        var engine = CreateEngine();
        var pid = StartProcess(engine);
        var actor = ScriptActors.ForProcess(pid);
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "keep", new PersistedScriptValue.TextValue("original")),
            actor);

        PersistedScriptValue deep = new PersistedScriptValue.TextValue("leaf");
        for (var depth = 0; depth <= ScriptStorageCodec.MaxDepth; depth++)
            deep = new PersistedScriptValue.ListValue([deep]);

        PersistedScriptValue?[] invalidValues =
        [
            null,
            new PersistedScriptValue.RealValue(double.NaN),
            new PersistedScriptValue.RealValue(double.PositiveInfinity),
            new PersistedScriptValue.RealValue(double.NegativeInfinity),
            new PersistedScriptValue.TextValue(null!),
            new PersistedScriptValue.MapValue(null!),
            new PersistedScriptValue.ListValue([null!]),
            deep
        ];

        foreach (var invalid in invalidValues)
        {
            var result = engine.ExecuteCommand(
                new SetScriptStorageCommand(pid, "key", invalid!),
                actor);
            Assert.False(result.IsSuccess);
            Assert.Equal("invalid-storage-value", result.RejectionCode);
        }

        var storage = GetStorage(engine, pid);
        Assert.Single(storage);
        Assert.Equal(new PersistedScriptValue.TextValue("original"), storage["keep"]);
    }

    [Fact]
    public void StorageCommands_EnforceProcessOwnershipAndActiveState()
    {
        var engine = CreateEngine();
        var first = StartProcess(engine);
        var second = StartProcess(engine);
        var firstActor = ScriptActors.ForProcess(first);

        var wrongProcess = engine.ExecuteCommand(
            new SetScriptStorageCommand(first, "key", new PersistedScriptValue.Int32Value(1)),
            ScriptActors.ForProcess(second));
        var nonScript = engine.ExecuteCommand(
            new SetScriptStorageCommand(first, "key", new PersistedScriptValue.Int32Value(1)),
            Actor.Terminal);
        var synthetic = engine.ExecuteCommand(
            new SetScriptStorageCommand(first, "key", new PersistedScriptValue.Int32Value(1)),
            ScriptActors.ForProcess(999));
        var missingProcess = engine.ExecuteCommand(
            new SetScriptStorageCommand(999, "key", new PersistedScriptValue.Int32Value(1)),
            ScriptActors.ForProcess(999));

        Assert.Equal("script-storage-forbidden", wrongProcess.RejectionCode);
        Assert.Equal("script-storage-forbidden", nonScript.RejectionCode);
        Assert.Equal("script-storage-forbidden", synthetic.RejectionCode);
        Assert.Equal("script-process-not-found", missingProcess.RejectionCode);
        Assert.Null(engine.ExecuteQuery(new GetScriptStorageQuery(first, ScriptActors.ForProcess(second))));
        Assert.Empty(GetStorage(engine, first));

        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(first, "key", new PersistedScriptValue.Int32Value(1)),
            firstActor);
        Assert.Single(GetStorage(engine, first));
        Assert.Empty(GetStorage(engine, second));

        TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(first), Actor.Terminal);
        var afterKill = engine.ExecuteCommand(
            new SetScriptStorageCommand(first, "key", new PersistedScriptValue.Int32Value(2)),
            firstActor);
        Assert.Equal("script-process-not-active", afterKill.RejectionCode);
        Assert.Null(engine.ExecuteQuery(new GetScriptStorageQuery(first, firstActor)));
        Assert.Null(engine.ExecuteQuery(new GetScriptStorageQuery(second, firstActor)));

        TestGame.ExecuteSuccess(engine, new CompleteScriptProcessCommand(first), Actor.System);
        Assert.Null(engine.ExecuteQuery(new GetScriptStorageQuery(first, firstActor)));
    }

    [Fact]
    public void GetScriptStorageQuery_ReturnsImmutableSnapshot()
    {
        var engine = CreateEngine();
        var pid = StartProcess(engine);
        var actor = ScriptActors.ForProcess(pid);
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "key", new PersistedScriptValue.TextValue("first")),
            actor);

        var before = GetStorage(engine, pid);
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "key", new PersistedScriptValue.TextValue("second")),
            actor);
        var after = GetStorage(engine, pid);

        Assert.Equal(new PersistedScriptValue.TextValue("first"), before["key"]);
        Assert.Equal(new PersistedScriptValue.TextValue("second"), after["key"]);
        Assert.Single(before);
    }

    [Fact]
    public void ScriptStorageCodec_NormalizesSupportedObjectsToPersistedValues()
    {
        AssertNormalized(null, PersistedScriptValue.Null);
        AssertNormalized("text", new PersistedScriptValue.TextValue("text"));
        AssertNormalized(true, new PersistedScriptValue.BoolValue(true));
        AssertNormalized((byte)3, new PersistedScriptValue.Int32Value(3));
        AssertNormalized((sbyte)-3, new PersistedScriptValue.Int32Value(-3));
        AssertNormalized((short)-4, new PersistedScriptValue.Int32Value(-4));
        AssertNormalized((ushort)5, new PersistedScriptValue.Int32Value(5));
        AssertNormalized(42, new PersistedScriptValue.Int32Value(42));
        AssertNormalized((uint)42, new PersistedScriptValue.Int32Value(42));
        AssertNormalized((uint)int.MaxValue + 1u, new PersistedScriptValue.Int64Value(int.MaxValue + 1L));
        AssertNormalized(5_000_000_000L, new PersistedScriptValue.Int64Value(5_000_000_000L));
        AssertNormalized((ulong)42, new PersistedScriptValue.Int32Value(42));
        AssertNormalized((ulong)long.MaxValue, new PersistedScriptValue.Int64Value(long.MaxValue));
        AssertNormalized(1.5f, new PersistedScriptValue.RealValue(1.5d));
        AssertNormalized(2.0d, new PersistedScriptValue.RealValue(2.0d));
        AssertNormalized(2.5m, new PersistedScriptValue.RealValue(2.5d));

        Assert.True(ScriptStorageCodec.TryNormalize(
            new Dictionary<string, object?>
            {
                ["list"] = new List<object?> { "a", 1, null },
                ["map"] = new Dictionary<string, object?> { ["nested"] = true }
            },
            out var normalized,
            out var error));
        Assert.Equal(string.Empty, error);
        var map = Assert.IsType<PersistedScriptValue.MapValue>(normalized);
        var list = Assert.IsType<PersistedScriptValue.ListValue>(map.Entries["list"]);
        Assert.Equal(
            [
                new PersistedScriptValue.TextValue("a"),
                new PersistedScriptValue.Int32Value(1),
                PersistedScriptValue.Null
            ],
            list.Items.ToArray());
        var nested = Assert.IsType<PersistedScriptValue.MapValue>(map.Entries["map"]);
        Assert.Equal(new PersistedScriptValue.BoolValue(true), nested.Entries["nested"]);
    }

    [Fact]
    public void ScriptStorageCodec_GenericReadOnlyDictionary_Normalized()
    {
        IReadOnlyDictionary<string, int> value = new GenericOnlyIntDictionary(
            ImmutableDictionary<string, int>.Empty.Add("answer", 42));

        Assert.True(ScriptStorageCodec.TryNormalize(value, out var normalized, out _));

        var map = Assert.IsType<PersistedScriptValue.MapValue>(normalized);
        Assert.Equal(new PersistedScriptValue.Int32Value(42), map.Entries["answer"]);
    }

    [Fact]
    public void ScriptStorageCodec_RejectsInvalidValues()
    {
        Assert.False(ScriptStorageCodec.TryNormalize(double.NaN, out _, out var nanError));
        Assert.Contains("finite", nanError, StringComparison.OrdinalIgnoreCase);
        Assert.False(ScriptStorageCodec.TryNormalize(double.PositiveInfinity, out _, out _));
        Assert.False(ScriptStorageCodec.TryNormalize(float.NegativeInfinity, out _, out _));
        Assert.False(ScriptStorageCodec.TryNormalize(ulong.MaxValue, out _, out _));
        Assert.False(ScriptStorageCodec.TryNormalize(new DateTime(2026, 1, 1), out _, out var typeError));
        Assert.Contains("DateTime", typeError, StringComparison.Ordinal);
        Assert.False(ScriptStorageCodec.TryNormalize(new Dictionary<int, string> { [1] = "x" }, out _, out _));

        var cyclicList = new List<object?>();
        cyclicList.Add(cyclicList);
        Assert.False(ScriptStorageCodec.TryNormalize(cyclicList, out _, out var cycleError));
        Assert.Contains("cycle", cycleError, StringComparison.OrdinalIgnoreCase);

        var cyclicMap = new Dictionary<string, object?>();
        cyclicMap["self"] = cyclicMap;
        Assert.False(ScriptStorageCodec.TryNormalize(cyclicMap, out _, out _));

        Assert.True(ScriptStorageCodec.TryNormalize(NestedList(ScriptStorageCodec.MaxDepth), out _, out var allowedError));
        Assert.Equal(string.Empty, allowedError);
        Assert.False(ScriptStorageCodec.TryNormalize(NestedList(ScriptStorageCodec.MaxDepth + 1), out _, out var depthError));
        Assert.Contains("deep", depthError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ScriptStorageCodec_ValidateRejectsMalformedPersistedValuesAndRoundTripsObjects()
    {
        PersistedScriptValue deep = new PersistedScriptValue.TextValue("leaf");
        for (var depth = 0; depth <= ScriptStorageCodec.MaxDepth; depth++)
            deep = new PersistedScriptValue.ListValue([deep]);

        PersistedScriptValue?[] invalid =
        [
            null,
            new PersistedScriptValue.RealValue(double.NaN),
            new PersistedScriptValue.TextValue(null!),
            new PersistedScriptValue.MapValue(null!),
            new PersistedScriptValue.ListValue([null!]),
            deep
        ];
        foreach (var value in invalid)
            Assert.False(ScriptStorageCodec.TryValidate(value, out var error), error ?? "expected invalid value");

        Assert.True(ScriptStorageCodec.TryNormalize(
            new Dictionary<string, object?>
            {
                ["items"] = new List<object?> { "a", 1, 2.5, null },
                ["count"] = 7,
                ["big"] = 5_000_000_000L,
                ["nested"] = new Dictionary<string, object?> { ["flag"] = true }
            },
            out var normalized,
            out _));
        Assert.True(ScriptStorageCodec.TryToObject(normalized, out var firstObject, out _));
        var first = Assert.IsType<Dictionary<string, object?>>(firstObject);
        var firstItems = Assert.IsType<List<object?>>(first["items"]);
        Assert.Equal(["a", 1, 2.5, null], firstItems);
        Assert.IsType<int>(first["count"]);
        Assert.IsType<long>(first["big"]);
        Assert.Equal(true, Assert.IsType<Dictionary<string, object?>>(first["nested"])["flag"]);

        firstItems.Add("mutated");
        Assert.True(ScriptStorageCodec.TryToObject(normalized, out var secondObject, out _));
        var second = Assert.IsType<Dictionary<string, object?>>(secondObject);
        Assert.Equal(["a", 1, 2.5, null], Assert.IsType<List<object?>>(second["items"]));
    }

    private static object? NestedList(int depth)
    {
        object? value = "leaf";
        for (var index = 0; index < depth; index++)
            value = new List<object?> { value };
        return value;
    }

    private static void AssertNormalized(object? input, PersistedScriptValue expected)
    {
        Assert.True(ScriptStorageCodec.TryNormalize(input, out var normalized, out var error), error);
        Assert.Equal(expected, normalized);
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
}
