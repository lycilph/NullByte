using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Tests.Projection;

public sealed class ViewProjectionTests
{
    private static GameView CreateView(decimal money) =>
        FakeGame.CreateView(new PlayerView(money, "home", "home", string.Empty, 1, 0d));

    [Fact]
    public void Constructor_WithCurrentView_AppliesInitialProjectionSynchronously()
    {
        var game = new FakeGame();
        game.Publish(CreateView(12m));
        var dispatcher = new QueuedDispatcher();
        var applied = new List<decimal>();

        using var projection = ViewProjection.Bind(
            game,
            dispatcher,
            view => view.Player.Money,
            applied.Add);

        Assert.Equal([12m], applied);
        Assert.Equal(0, dispatcher.PendingCount);
    }

    [Fact]
    public void Bind_WhenSessionEmitsInitialSynchronously_AppliesInitialViewOnce()
    {
        var game = new FakeGame();
        game.Publish(CreateView(7m));
        using var session = new GameSession(game);
        var applied = new List<decimal>();

        using var projection = ViewProjection.Bind(
            session,
            new ImmediateDispatcher(),
            view => view.Player.Money,
            applied.Add);

        Assert.Equal([7m], applied);
    }

    [Fact]
    public void Views_WhenDispatcherQueues_ProjectsImmediatelyAndAppliesLatestCoalesced()
    {
        var game = new FakeGame();
        game.Publish(CreateView(1m));
        var dispatcher = new QueuedDispatcher();
        var projected = new List<decimal>();
        var applied = new List<decimal>();

        using var projection = ViewProjection.Bind(
            game,
            dispatcher,
            view =>
            {
                var money = view.Player.Money;
                projected.Add(money);
                return money;
            },
            applied.Add);

        game.Publish(CreateView(2m));
        game.Publish(CreateView(3m));
        game.Publish(CreateView(4m));

        Assert.Equal([1m, 2m, 3m, 4m], projected);
        Assert.Equal([1m], applied);
        Assert.Equal(1, dispatcher.PendingCount);

        dispatcher.RunAll();

        Assert.Equal([1m, 4m], applied);
    }

    [Fact]
    public void Publish_WhileApplyIsRunning_AppliesNewestViewOnNextPass()
    {
        var game = new FakeGame();
        game.Publish(CreateView(1m));
        var dispatcher = new QueuedDispatcher();
        var applied = new List<decimal>();

        using var projection = ViewProjection.Bind(
            game,
            dispatcher,
            view => view.Player.Money,
            money =>
            {
                applied.Add(money);
                if (money == 2m)
                    game.Publish(CreateView(3m));
            });

        game.Publish(CreateView(2m));
        dispatcher.RunAll();

        Assert.Equal([1m, 2m, 3m], applied);
    }

    [Fact]
    public void Dispose_WithQueuedAndFutureViews_DropsThemAndIsIdempotent()
    {
        var game = new FakeGame();
        game.Publish(CreateView(1m));
        var dispatcher = new QueuedDispatcher();
        var applied = new List<decimal>();

        var projection = ViewProjection.Bind(
            game,
            dispatcher,
            view => view.Player.Money,
            applied.Add);
        game.Publish(CreateView(2m));

        projection.Dispose();
        projection.Dispose();
        dispatcher.RunAll();
        game.Publish(CreateView(3m));

        Assert.Equal([1m], applied);
        Assert.Equal(0, dispatcher.PendingCount);
        Assert.True(projection.IsDisposed);
    }

    [Fact]
    public void TryPost_WhileActiveAndAfterDispose_MarshalsOnlyLiveContinuations()
    {
        var game = new FakeGame();
        var dispatcher = new QueuedDispatcher();
        using var projection = ViewProjection.Bind(
            game,
            dispatcher,
            static view => view,
            static _ => { });
        var executed = new List<int>();

        Assert.True(projection.TryPost(() => executed.Add(1)));
        dispatcher.RunAll();
        Assert.Equal([1], executed);

        Assert.True(projection.TryPost(() => executed.Add(2)));
        projection.Dispose();

        Assert.False(projection.TryPost(() => executed.Add(3)));
        dispatcher.RunAll();
        Assert.Equal([1], executed);
    }

    [Fact]
    public void Bind_WhenSessionReplacesGame_ProjectsReplacementCurrentAndUpdates()
    {
        var first = new FakeGame();
        first.Publish(CreateView(1m));
        var second = new FakeGame();
        second.Publish(CreateView(9m));
        using var session = new GameSession(first);
        var dispatcher = new QueuedDispatcher();
        var applied = new List<decimal>();

        using var projection = ViewProjection.Bind(
            session,
            dispatcher,
            view => view.Player.Money,
            applied.Add);
        dispatcher.RunAll();
        Assert.Equal([1m], applied);

        session.Replace(second);
        Assert.Equal([1m], applied);

        dispatcher.RunAll();
        Assert.Equal([1m, 9m], applied);
    }
}
