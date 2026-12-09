using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameDynamicViewStreamTests
{
    [Fact]
    public async Task Publish_WhenObserverIsSlow_CoalescesIntermediateDynamicSnapshots()
    {
        var stream = new GameDynamicViewStream();
        using var callbackStarted = new ManualResetEventSlim();
        using var releaseCallback = new ManualResetEventSlim();
        var observer = new BlockingObserver(callbackStarted, releaseCallback);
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

    private static GameDynamicView CreateView(decimal money) =>
        new(
            money,
            1,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            [],
            GameBotnetView.Empty);

    private sealed class BlockingObserver(
        ManualResetEventSlim callbackStarted,
        ManualResetEventSlim releaseCallback) : IObserver<GameDynamicView>
    {
        public List<decimal> Values { get; } = [];

        public void OnNext(GameDynamicView value)
        {
            Values.Add(value.PlayerMoney);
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
}
