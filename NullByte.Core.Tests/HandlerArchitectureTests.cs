using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Reflection;

namespace NullByte.Core.Tests;

public sealed class HandlerArchitectureTests
{
    private static readonly GameLoopOptions TestOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 4,
        MaxBatchSize = 8
    };

    [Fact]
    public void RegisterCommand_DuplicateType_ThrowsNamingMessageType()
    {
        var registry = new GameHandlerRegistry();
        var handler = new DelegateCommandHandler<EarnMoneyCommand, decimal>((command, actor, context) =>
            PlayerHandlers.Handle(command, actor, context));
        registry.RegisterCommand(handler);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            registry.RegisterCommand(handler));

        Assert.Contains(nameof(EarnMoneyCommand), exception.Message);
    }

    [Fact]
    public void RegisterQuery_DuplicateType_ThrowsNamingMessageType()
    {
        var registry = new GameHandlerRegistry();
        var handler = new DelegateQueryHandler<GetMoneyQuery, decimal>((query, context) =>
            PlayerHandlers.Handle(query, context));
        registry.RegisterQuery(handler);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            registry.RegisterQuery(handler));

        Assert.Contains(nameof(GetMoneyQuery), exception.Message);
    }

    [Fact]
    public void RegisterUpdate_DuplicateOrder_ThrowsNamingOrder()
    {
        var registry = new GameHandlerRegistry();
        registry.RegisterUpdate(new RecordingUpdateHandler(_ => { }), 100);

        var exception = Assert.Throws<InvalidOperationException>(() =>
            registry.RegisterUpdate(new RecordingUpdateHandler(_ => { }), 100));

        Assert.Contains("100", exception.Message);
    }

    [Fact]
    public void RegisterUpdate_NegativeOrder_Throws()
    {
        var registry = new GameHandlerRegistry();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            registry.RegisterUpdate(new RecordingUpdateHandler(_ => { }), -1));
    }

    [Fact]
    public void ExecuteCommand_UnregisteredCommand_ReturnsFailedResult()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);

        var result = engine.ExecuteCommand(new UnregisteredCommand(), Actor.Ui);

        Assert.False(result.IsSuccess);
        Assert.Contains(nameof(UnregisteredCommand), result.Message);
    }

    [Fact]
    public void ExecuteQuery_UnregisteredQuery_ThrowsNotSupportedException()
    {
        var engine = new GameEngine(TestOptions, TestSetup.Starter);

        var exception = Assert.Throws<NotSupportedException>(() =>
            engine.ExecuteQuery(new UnregisteredQuery()));

        Assert.Contains(nameof(UnregisteredQuery), exception.Message);
    }

    [Fact]
    public void UpdatePipeline_ExecutesHandlersInAscendingOrder()
    {
        var registry = new GameHandlerRegistry();
        var order = new List<int>();
        registry.RegisterUpdate(new RecordingUpdateHandler(_ => order.Add(300)), 300);
        registry.RegisterUpdate(new RecordingUpdateHandler(_ => order.Add(100)), 100);
        registry.RegisterUpdate(new RecordingUpdateHandler(_ => order.Add(200)), 200);
        var pipeline = new GameUpdatePipeline(registry);
        var state = new GameState(TestSetup.Starter);
        var context = new GameContext(
            state,
            TestSetup.Starter,
            new GameClock(TimeSpan.Zero, 1d, false),
            fixedStep: TimeSpan.FromMilliseconds(50));

        pipeline.Execute(context);

        Assert.Equal([100, 200, 300], order);
    }

    [Fact]
    public void CommandDispatcher_PassesActorAndCollectsEmittedEvents()
    {
        var registry = new GameHandlerRegistry();
        var receivedActor = default(Actor);
        var receivedContext = default(IGameContext);
        registry.RegisterCommand(new DelegateCommandHandler<EarnMoneyCommand, decimal>((command, actor, context) =>
        {
            receivedActor = actor;
            receivedContext = context;
            return PlayerHandlers.Handle(command, actor, context);
        }));
        var dispatcher = new GameCommandDispatcher(registry);
        var state = new GameState(TestSetup.Starter);
        var events = new List<GameEvent>();
        var context = new GameContext(
            state,
            TestSetup.Starter,
            new GameClock(TimeSpan.Zero, 1d, false),
            events.Add,
            () => throw new InvalidOperationException("Prestige should not be invoked."));

        var result = dispatcher.ExecuteCommand(
            new EarnMoneyCommand(12m, "test"),
            new Actor(ActorKind.Terminal, "t"),
            context);

        Assert.True(result.IsSuccess);
        Assert.Equal(12m, result.Value);
        Assert.Equal(new Actor(ActorKind.Terminal, "t"), receivedActor);
        Assert.Same(context, receivedContext);
        var earned = Assert.IsType<MoneyEarned>(Assert.Single(events));
        Assert.Equal(12m, earned.Amount);
    }

    [Fact]
    public void QueryDispatcher_ReceivesSharedGameContext()
    {
        var registry = new GameHandlerRegistry();
        IGameContext? received = null;
        registry.RegisterQuery(new DelegateQueryHandler<GetMoneyQuery, decimal>((query, context) =>
        {
            received = context;
            return PlayerHandlers.Handle(query, context);
        }));
        var dispatcher = new GameCommandDispatcher(registry);
        var state = new GameState(TestSetup.Starter);
        var context = new GameContext(
            state,
            TestSetup.Starter,
            new GameClock(TimeSpan.Zero, 1d, false));

        var result = dispatcher.ExecuteQuery(new GetMoneyQuery(), context);

        Assert.Equal(0m, result);
        Assert.Same(context, received);
    }

    [Fact]
    public void GameFeatureRegistration_RegistersEveryCoreCommandAndQueryType()
    {
        var registry = new GameHandlerRegistry();
        GameFeatureRegistration.RegisterAll(registry);
        var assembly = typeof(ICommand<>).Assembly;
        var commandTypes = FindMessageTypes(assembly, typeof(ICommand<>));
        var queryTypes = FindMessageTypes(assembly, typeof(IQuery<>));

        Assert.NotEmpty(commandTypes);
        Assert.NotEmpty(queryTypes);
        Assert.All(commandTypes, type => Assert.True(
            registry.HasCommandRegistration(type),
            $"Missing command handler registration for '{type.Name}'."));
        Assert.All(queryTypes, type => Assert.True(
            registry.HasQueryRegistration(type),
            $"Missing query handler registration for '{type.Name}'."));
    }

    [Fact]
    public void GameFeatureRegistration_RegistersUpdatesInDocumentedInitialOrder()
    {
        var registry = new GameHandlerRegistry();

        GameFeatureRegistration.RegisterAll(registry);

        Assert.Equal([100, 200, 300], registry.Updates.Select(update => update.Order).ToArray());
    }

    private static IReadOnlyList<Type> FindMessageTypes(Assembly assembly, Type genericContract) =>
        assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false })
            .Where(type => type.GetInterfaces().Any(contract =>
                contract.IsGenericType && contract.GetGenericTypeDefinition() == genericContract))
            .ToArray();

    private sealed record UnregisteredCommand : ICommand<bool>;

    private sealed record UnregisteredQuery : IQuery<bool>;

    private sealed class RecordingUpdateHandler(Action<IGameContext> handle) : IGameUpdateHandler
    {
        public void Handle(IGameContext context) => handle(context);
    }
}
