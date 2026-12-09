using System.Collections.Concurrent;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameViewStreamTests
{
    [Fact]
    public async Task Publish_SubscriberReceivesSnapshotOnDeliveryWorker()
    {
        var stream = new GameViewStream();
        var observer = new RecordingObserver();
        using var subscription = stream.Subscribe(observer);
        var publishingThreadId = 0;
        var published = false;

        var delivery = stream.RunAsync();
        var publisher = new Thread(() =>
        {
            publishingThreadId = Environment.CurrentManagedThreadId;
            published = stream.Publish(CreateView(10));
            stream.Complete();
        });
        publisher.Start();
        publisher.Join();

        Assert.True(published);
        var received = await observer.Received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await delivery;

        Assert.Equal(10m, received.PlayerMoney);
        Assert.NotEqual(publishingThreadId, observer.DeliveryThreadId);
        Assert.True(observer.Completed.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Subscribe_AfterPublication_DoesNotReceiveHistoricalSnapshot()
    {
        var stream = new GameViewStream();
        var originalObserver = new RecordingObserver();
        var lateObserver = new RecordingObserver();
        using var originalSubscription = stream.Subscribe(originalObserver);

        var delivery = stream.RunAsync();
        Assert.True(stream.Publish(CreateView(10)));
        Assert.Equal(10m, (await originalObserver.Received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)).PlayerMoney);
        using var lateSubscription = stream.Subscribe(lateObserver);
        Assert.True(stream.Publish(CreateView(20)));
        stream.Complete();

        await delivery;

        Assert.Equal(10m, originalObserver.Values.First().PlayerMoney);
        Assert.Equal(20m, (await lateObserver.Received.Task).PlayerMoney);
        Assert.Equal(2, originalObserver.Values.Count);
        Assert.Single(lateObserver.Values);
    }

    [Fact]
    public async Task Subscribe_AfterCompletion_NotifiesObserverOfCompletion()
    {
        var stream = new GameViewStream();
        var delivery = stream.RunAsync();
        stream.Complete();
        await delivery;

        var observer = new RecordingObserver();
        using var subscription = stream.Subscribe(observer);

        Assert.True(observer.Completed.Task.IsCompletedSuccessfully);
        Assert.Empty(observer.Values);
    }

    [Fact]
    public async Task Publish_WhenObserverIsSlow_CoalescesIntermediateSnapshots()
    {
        var stream = new GameViewStream();
        using var callbackStarted = new ManualResetEventSlim();
        using var releaseCallback = new ManualResetEventSlim();
        var observer = new BlockingRecordingObserver(callbackStarted, releaseCallback);
        using var subscription = stream.Subscribe(observer);
        var delivery = stream.RunAsync();

        try
        {
            Assert.True(stream.Publish(CreateView(1)));
            Assert.True(callbackStarted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            Assert.True(stream.Publish(CreateView(2)));
            Assert.True(stream.Publish(CreateView(3)));
            releaseCallback.Set();
            stream.Complete();

            await delivery;

            Assert.Equal(new[] { 1m, 3m }, observer.Values.ToArray());
        }
        finally
        {
            releaseCallback.Set();
        }
    }

    [Fact]
    public async Task DisposeSubscription_BeforeDelivery_SuppressesPendingNotifications()
    {
        var stream = new GameViewStream();
        using var callbackStarted = new ManualResetEventSlim();
        using var releaseCallback = new ManualResetEventSlim();
        var blockingObserver = new BlockingRecordingObserver(callbackStarted, releaseCallback);
        var disposedObserver = new RecordingObserver();
        IDisposable? disposedSubscription = null;
        using var blockingSubscription = stream.Subscribe(blockingObserver);
        var delivery = stream.RunAsync();

        try
        {
            Assert.True(stream.Publish(CreateView(1)));
            Assert.True(callbackStarted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
            disposedSubscription = stream.Subscribe(disposedObserver);
            Assert.True(stream.Publish(CreateView(2)));
            disposedSubscription.Dispose();
            releaseCallback.Set();
            stream.Complete();

            await delivery;

            Assert.Empty(disposedObserver.Values);
        }
        finally
        {
            disposedSubscription?.Dispose();
            releaseCallback.Set();
        }
    }

    [Fact]
    public async Task Publish_WhenObserverThrows_NotifiesErrorAndContinuesForOtherObservers()
    {
        var stream = new GameViewStream();
        var throwingObserver = new ThrowingObserver();
        var recordingObserver = new RecordingObserver();
        using var throwingSubscription = stream.Subscribe(throwingObserver);
        using var recordingSubscription = stream.Subscribe(recordingObserver);
        var delivery = stream.RunAsync();

        Assert.True(stream.Publish(CreateView(42)));
        stream.Complete();
        await delivery;

        Assert.IsType<InvalidOperationException>(await throwingObserver.Error.Task);
        Assert.Equal(42m, (await recordingObserver.Received.Task).PlayerMoney);
    }

    [Fact]
    public async Task Complete_WithError_NotifiesObserversOfErrorInsteadOfCompletion()
    {
        var stream = new GameViewStream();
        var observer = new ErrorRecordingObserver();
        using var subscription = stream.Subscribe(observer);
        var delivery = stream.RunAsync();

        stream.Complete(new InvalidOperationException("Producer failed."));
        await delivery;

        Assert.Equal("Producer failed.", (await observer.Error.Task).Message);
        Assert.False(observer.IsCompleted);
    }

    [Fact]
    public async Task Subscribe_AfterFaultedCompletion_NotifiesObserverOfError()
    {
        var stream = new GameViewStream();
        var delivery = stream.RunAsync();
        stream.Complete(new InvalidOperationException("Producer failed."));
        await delivery;

        var observer = new ErrorRecordingObserver();
        using var subscription = stream.Subscribe(observer);

        Assert.Equal("Producer failed.", (await observer.Error.Task).Message);
        Assert.False(observer.IsCompleted);
    }

    [Fact]
    public async Task Complete_WithError_StillDeliversPublishedValuesFirst()
    {
        var stream = new GameViewStream();
        var observer = new ErrorRecordingObserver();
        using var subscription = stream.Subscribe(observer);
        var delivery = stream.RunAsync();

        Assert.True(stream.Publish(CreateView(5)));
        stream.Complete(new InvalidOperationException("Producer failed."));
        await delivery;

        Assert.Equal(5m, Assert.Single(observer.Values));
        Assert.NotNull(await observer.Error.Task);
    }

    private static GameView CreateView(decimal money) =>
        new(money, ImmutableArray<GameServerView>.Empty);

    private sealed class RecordingObserver : IObserver<GameView>
    {
        public ConcurrentQueue<GameView> Values { get; } = new();

        public TaskCompletionSource<GameView> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Completed { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int DeliveryThreadId { get; private set; }

        public void OnNext(GameView value)
        {
            DeliveryThreadId = Environment.CurrentManagedThreadId;
            Values.Enqueue(value);
            Received.TrySetResult(value);
        }

        public void OnError(Exception error) => Received.TrySetException(error);

        public void OnCompleted() => Completed.TrySetResult();
    }

    private sealed class BlockingRecordingObserver(
        ManualResetEventSlim callbackStarted,
        ManualResetEventSlim releaseCallback) : IObserver<GameView>
    {
        public ConcurrentQueue<decimal> Values { get; } = new();

        public void OnNext(GameView value)
        {
            Values.Enqueue(value.PlayerMoney);
            if (value.PlayerMoney == 1m)
            {
                callbackStarted.Set();
                if (!releaseCallback.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken))
                    throw new TimeoutException("The test did not release the observer.");
            }
        }

        public void OnError(Exception error) => throw error;

        public void OnCompleted() { }
    }

    private sealed class ThrowingObserver : IObserver<GameView>
    {
        public TaskCompletionSource<Exception> Error { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameView value) => throw new InvalidOperationException("Expected test exception.");

        public void OnError(Exception error) => Error.TrySetResult(error);

        public void OnCompleted() { }
    }

    private sealed class ErrorRecordingObserver : IObserver<GameView>
    {
        public ConcurrentQueue<decimal> Values { get; } = new();

        public TaskCompletionSource<Exception> Error { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsCompleted { get; private set; }

        public void OnNext(GameView value) => Values.Enqueue(value.PlayerMoney);

        public void OnError(Exception error) => Error.TrySetResult(error);

        public void OnCompleted() => IsCompleted = true;
    }
}
