using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameQueryHandlerRegistryTests
{
    [Fact]
    public void Register_AndHandle_DispatchesToMatchingTypedHandler()
    {
        var registry = new GameQueryHandlerRegistry();
        registry.Register(new TestQueryHandler());
        var state = GameRuntimeTestFactory.CreateState();

        var result = registry.Handle(new TestQuery("value"), state);

        Assert.Equal("handled:value", result);
    }

    [Fact]
    public void Register_DuplicateQueryType_Throws()
    {
        var registry = new GameQueryHandlerRegistry();
        registry.Register(new TestQueryHandler());

        Assert.Throws<InvalidOperationException>(() => registry.Register(new TestQueryHandler()));
    }

    [Fact]
    public void Register_AfterSeal_Throws()
    {
        var registry = new GameQueryHandlerRegistry();
        registry.Seal();

        Assert.Throws<InvalidOperationException>(() => registry.Register(new TestQueryHandler()));
    }

    [Fact]
    public void Handle_WithoutRegisteredHandler_Throws()
    {
        var registry = new GameQueryHandlerRegistry();

        var exception = Assert.Throws<InvalidOperationException>(
            () => registry.Handle(new TestQuery("value"), GameRuntimeTestFactory.CreateState()));

        Assert.Contains(nameof(TestQuery), exception.Message, StringComparison.Ordinal);
    }

    private sealed record TestQuery(string Value) : IGameQuery<string>;

    private sealed class TestQueryHandler : IGameQueryHandler<TestQuery, string>
    {
        public string Handle(TestQuery query, GameState state) => $"handled:{query.Value}";
    }
}
