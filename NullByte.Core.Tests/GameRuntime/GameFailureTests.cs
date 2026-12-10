using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Activities;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameFailureTests
{
    private static readonly Actor terminal = new(ActorKind.Terminal, "");
    private static readonly TimeSpan waitLimit = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task SubmitAsync_WhenFactsProcessorThrows_ReportsItAndKeepsTheRuntimeRunning()
    {
        var timeProvider = new ManualTimeProvider();
        var reported = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var game = CreateGame(
            new StartOperationHandler("operation.completed"),
            new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider,
                commandExceptionObserver: exception => reported.TrySetResult(exception)),
            new FailOnFactProcessor("operation.completed"));

        await using (game)
        {
            var submission = game.SubmitAsync(
                new StartOperationCommand(),
                terminal,
                TestContext.Current.CancellationToken);
            await WaitForActiveOperationAsync(game);

            // The operation completes in a later loop iteration than the one that accepted the command.
            timeProvider.Advance(TimeSpan.FromMilliseconds(20));

            var result = await submission.WaitAsync(waitLimit, TestContext.Current.CancellationToken);
            var exception = await reported.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken);

            // Authored content failing must not end the session: the command's own result stands.
            Assert.True(result.IsSuccess);
            Assert.Equal("Simulated consequence failure.", exception.Message);

            var followUp = game.SubmitAsync(
                new StartOperationCommand(),
                terminal,
                TestContext.Current.CancellationToken);
            await WaitForActiveOperationAsync(game);
            timeProvider.Advance(TimeSpan.FromMilliseconds(20));
            Assert.True((await followUp.WaitAsync(waitLimit, TestContext.Current.CancellationToken)).IsSuccess);
        }
    }

    [Fact]
    public async Task DisposeAsync_WhenOperationIsStillRunning_RejectsTheWaitingCommandAsShutdown()
    {
        var game = CreateGame(
            new StartOperationHandler("operation.completed", TimeSpan.FromMinutes(10)),
            new GameRuntimeOptions(timeProvider: new ManualTimeProvider()));

        var submission = game.SubmitAsync(
            new StartOperationCommand(),
            terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        await game.DisposeAsync();

        var result = await submission.WaitAsync(waitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal(CommandResultCodes.GameShutdown, result.Code);
    }

    [Fact]
    public async Task SubmitAsync_WhenOperationPublishesFactWithoutIdentifier_FaultsTheRuntime()
    {
        var timeProvider = new ManualTimeProvider();
        var game = CreateGame(
            new StartOperationHandler(""),
            new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider));

        try
        {
            var submission = game.SubmitAsync(
                new StartOperationCommand(),
                terminal,
                TestContext.Current.CancellationToken);
            await WaitForActiveOperationAsync(game);
            timeProvider.Advance(TimeSpan.FromMilliseconds(20));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => submission.WaitAsync(waitLimit, TestContext.Current.CancellationToken));
        }
        finally
        {
            await DisposeFaultedGameAsync(game);
        }
    }

    [Fact]
    public async Task SubmitAsync_WhenHandlerThrows_FailsTheCommandAndReportsTheException()
    {
        var reported = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registry = new CommandHandlerRegistry();
        registry.Register<ThrowingCommand, int>(new ThrowingHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(commandExceptionObserver: exception => reported.TrySetResult(exception)), activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new ThrowingCommand(),
            terminal,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Failed, result.Status);
        Assert.Equal("command-execution-failed", result.Code);
        var exception = await reported.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken);
        Assert.Equal("Simulated handler failure.", exception.Message);
    }

    [Fact]
    public async Task SubmitAsync_WhenExceptionObserverThrows_StillFailsOnlyTheCommand()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<ThrowingCommand, int>(new ThrowingHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                commandExceptionObserver: _ => throw new InvalidOperationException("Observer failure.")), activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new ThrowingCommand(),
            terminal,
            TestContext.Current.CancellationToken);
        var followUp = await game.SubmitAsync(
            new ThrowingCommand(),
            terminal,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Failed, result.Status);
        Assert.Equal(CommandResultStatus.Failed, followUp.Status);
    }

    private static Game CreateGame(
        StartOperationHandler handler,
        GameRuntimeOptions options,
        IFactsProcessor? factsProcessor = null)
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<StartOperationCommand, int>(handler);

        return new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            options,
            factsProcessor: factsProcessor, activityCatalog: ActivityCatalog.Empty);
    }

    private static async Task WaitForActiveOperationAsync(Game game)
    {
        using var timeout = new CancellationTokenSource(waitLimit);
        while (game.Current.Operations.IsEmpty)
            await Task.Delay(1, timeout.Token);
    }

    private static async Task DisposeFaultedGameAsync(Game game)
    {
        try
        {
            await game.DisposeAsync();
        }
        catch (InvalidOperationException)
        {
            // The runtime failure is expected and has already been asserted.
        }
    }

    private sealed record TestFact(string Id) : IGameFact;

    private sealed record StartOperationCommand : ICommand<int>;

    private sealed class StartOperationHandler(string completionFactId, TimeSpan? duration = null)
        : ICommandHandler<StartOperationCommand, int>
    {
        public CommandResult<int> Handle(
            StartOperationCommand command,
            GameState state,
            CommandContext context)
        {
            var completion = context.StartOperation(
                "test-operation",
                "test-target",
                duration ?? TimeSpan.FromMilliseconds(10),
                _ => 1,
                (_, operation) => operation.PublishFact(new TestFact(completionFactId)));

            return CommandResult<int>.Pending(completion);
        }
    }

    private sealed class FailOnFactProcessor(string factId) : IFactsProcessor
    {
        public void Process(GameState state, IReadOnlyList<IGameFact> facts, GameTickContext context)
        {
            if (facts.Any(fact => fact.Id == factId))
                throw new InvalidOperationException("Simulated consequence failure.");
        }
    }

    private sealed record ThrowingCommand : ICommand<int>;

    private sealed class ThrowingHandler : ICommandHandler<ThrowingCommand, int>
    {
        public CommandResult<int> Handle(
            ThrowingCommand command,
            GameState state,
            CommandContext context) =>
            throw new InvalidOperationException("Simulated handler failure.");
    }
}
