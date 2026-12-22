using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class OperationWaiterTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static HackResult Started(long operationId = 1) =>
        new(operationId, "n00dles", TimeSpan.FromSeconds(5));

    private static GrowResult StartedGrow(long operationId = 1) =>
        new(operationId, "n00dles", TimeSpan.FromSeconds(5));

    private static HackCompleted Completion(long operationId = 1) =>
        new(operationId, "n00dles", true, 12.5m, 1.25, 4.5);

    private static OperationCanceled Cancellation(long operationId = 1, Actor? owner = null) =>
        new(operationId, "hack", "n00dles", owner ?? Actor.Terminal);

    [Fact]
    public async Task WaitAsync_CompletionEmittedBeforeStartReturns_IsBufferedById()
    {
        var game = new FakeGame();
        var completed = Completion(7);
        game.SendHandler = (_, _) =>
        {
            game.Publish(completed);
            return Task.FromResult<object?>(CommandResult<HackResult>.Success(Started(7)));
        };
        var waiter = new OperationWaiter(game);

        var outcome = await waiter.WaitAsync(Actor.Terminal, new HackCommand(2), TestCancellation);

        var result = Assert.IsType<OperationWaitOutcome<HackResult>.Completed>(outcome);
        Assert.Equal(7, result.Started.OperationId);
        Assert.Same(completed, result.Event);
        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Terminal, sent.Actor);
        Assert.Equal(new HackCommand(2), sent.Command);
    }

    [Fact]
    public async Task WaitAsync_CancellationEmittedBeforeStartReturns_IsBufferedById()
    {
        var game = new FakeGame();
        var canceled = Cancellation(7);
        game.SendHandler = (_, _) =>
        {
            game.Publish(canceled);
            return Task.FromResult<object?>(CommandResult<HackResult>.Success(Started(7)));
        };
        var waiter = new OperationWaiter(game);

        var outcome = await waiter.WaitAsync(Actor.Terminal, new HackCommand(), TestCancellation);

        var result = Assert.IsType<OperationWaitOutcome<HackResult>.Canceled>(outcome);
        Assert.Equal(7, result.Started.OperationId);
        Assert.Same(canceled, result.Event);
    }

    [Fact]
    public async Task WaitAsync_EventsForOtherOperations_AreIgnoredUntilMatchingCompletion()
    {
        var game = new FakeGame();
        game.SendHandler = (_, _) =>
            Task.FromResult<object?>(CommandResult<HackResult>.Success(Started(7)));
        var waiter = new OperationWaiter(game);

        var pending = waiter.WaitAsync(Actor.Script("s1"), new HackCommand(), TestCancellation);
        Assert.False(pending.IsCompleted);

        game.Publish(Completion(8));
        game.Publish(Cancellation(8));
        Assert.False(pending.IsCompleted);

        var completion = Completion(7);
        game.Publish(completion);

        var outcome = await pending;
        var result = Assert.IsType<OperationWaitOutcome<HackResult>.Completed>(outcome);
        Assert.Equal(7, result.Started.OperationId);
        Assert.Same(completion, result.Event);
    }

    [Fact]
    public async Task WaitAsync_OperationCanceledEventAfterStart_ReturnsCanceledOutcome()
    {
        var game = new FakeGame();
        game.SendHandler = (_, _) =>
            Task.FromResult<object?>(CommandResult<HackResult>.Success(Started(3)));
        var waiter = new OperationWaiter(game);

        var pending = waiter.WaitAsync(Actor.Script("s1"), new HackCommand(), TestCancellation);
        var canceled = Cancellation(3, Actor.Script("s1"));
        game.Publish(canceled);

        var outcome = await pending;
        var result = Assert.IsType<OperationWaitOutcome<HackResult>.Canceled>(outcome);
        Assert.Same(canceled, result.Event);
    }

    [Fact]
    public async Task WaitAsync_RejectedStart_ReturnsRejectionWithoutWaiting()
    {
        var game = new FakeGame();
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<HackResult>.Rejected("server-not-hackable", "Server cannot be hacked."));
        var waiter = new OperationWaiter(game);

        var outcome = await waiter.WaitAsync(Actor.Terminal, new HackCommand(), TestCancellation);

        var rejected = Assert.IsType<OperationWaitOutcome<HackResult>.Rejected>(outcome);
        Assert.Equal("server-not-hackable", rejected.Code);
        Assert.Equal("Server cannot be hacked.", rejected.Message);
    }

    [Fact]
    public async Task WaitAsync_GrowCompletion_IsMatchedByOperationId()
    {
        var game = new FakeGame();
        game.SendHandler = (_, _) =>
            Task.FromResult<object?>(CommandResult<GrowResult>.Success(StartedGrow(4)));
        var waiter = new OperationWaiter(game);
        var pending = waiter.WaitAsync(Actor.Script("s1"), new GrowCommand(2), TestCancellation);
        var completed = new GrowCompleted(4, "n00dles", 50m, 3.01, 4.5);

        game.Publish(completed);

        var outcome = await pending;
        var result = Assert.IsType<OperationWaitOutcome<GrowResult>.Completed>(outcome);
        Assert.Equal(4, result.Started.OperationId);
        Assert.Same(completed, result.Event);
    }

    [Fact]
    public async Task WaitAsync_CallerTokenCanceled_ThrowsWithoutReportingOperationCanceled()
    {
        var game = new FakeGame();
        game.SendHandler = (_, _) =>
            Task.FromResult<object?>(CommandResult<GrowResult>.Success(StartedGrow(4)));
        var waiter = new OperationWaiter(game);
        using var cancellation = new CancellationTokenSource();

        var pending = waiter.WaitAsync(Actor.Terminal, new GrowCommand(), cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
    }
}
