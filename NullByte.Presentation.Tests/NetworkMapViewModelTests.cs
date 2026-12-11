using System.Collections.Immutable;
using System.Reactive.Subjects;
using System.Windows.Threading;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class NetworkMapViewModelTests
{
    [Fact]
    public async Task Constructor_WithoutActivation_DoesNotQueryTheGame()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        using var viewModel = new NetworkMapViewModel(session);

        Assert.Equal(0, game.TotalQueryCount);
        Assert.Empty(viewModel.Servers);
    }

    [Fact]
    public async Task RefreshAvailabilityAsync_ProgramOwned_QueriesOnlyTheProgramCatalog()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new NetworkMapViewModel(session);

        var refresh = viewModel.RefreshAvailabilityAsync();
        PumpDispatcher(dispatcher);
        var unlocked = await refresh;

        Assert.True(unlocked);
        Assert.True(viewModel.IsUnlocked);
        Assert.Equal(1, game.QueryCount<GetProgramCatalogQuery>());
        Assert.Equal(0, game.QueryCount<GetNetworkOverviewQuery>());
        Assert.Equal(0, game.QueryCount<GetPlayerProfileQuery>());
    }

    [Fact]
    public async Task Activate_LoadsMapAndStopsRefreshingAfterDeactivation()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new NetworkMapViewModel(session);

        viewModel.Activate();
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);

        var server = Assert.Single(viewModel.Servers);
        Assert.Equal("home", server.Hostname);
        var overviewQueriesAfterLoad = game.QueryCount<GetNetworkOverviewQuery>();
        Assert.True(overviewQueriesAfterLoad >= 1);

        viewModel.Deactivate();
        game.PublishLocationChanged();
        PumpDispatcher(dispatcher);

        Assert.Equal(overviewQueriesAfterLoad, game.QueryCount<GetNetworkOverviewQuery>());
    }

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeGame : IGame, IGameQueries
    {
        private readonly Subject<GameDynamicView> views = new();
        private readonly Subject<GameEvent> events = new();
        private readonly Dictionary<Type, int> queryCounts = [];
        private readonly Guid homeId = Guid.NewGuid();

        public int TotalQueryCount => queryCounts.Values.Sum();

        public GameDynamicView Current { get; } = new(0, 1, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => events;
        public GameClock Clock { get; } = new();

        public int QueryCount<TQuery>() => queryCounts.GetValueOrDefault(typeof(TQuery));

        public void PublishLocationChanged() => events.OnNext(new PlayerLocationChangedEvent(1, "home", true));

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default)
        {
            queryCounts[query.GetType()] = QueryCountOf(query.GetType()) + 1;
            return query switch
            {
                GetProgramCatalogQuery => Task.FromResult((TResult)(object)ImmutableArray.Create(
                    new ProgramListingView("network-map", "Network Map Software", "Shows the network map.", 100m, true))),
                GetNetworkOverviewQuery => Task.FromResult((TResult)(object)new NetworkOverviewView(
                    1,
                    ImmutableArray.Create(new NetworkServerSummaryView(homeId, "home", [], IsCurrent: true, HasRootAccess: true)))),
                GetPlayerProfileQuery => Task.FromResult((TResult)(object)new PlayerProfileView(homeId, homeId, "", ImmutableArray.Create(homeId))),
                _ => throw new NotSupportedException(query.GetType().Name)
            };
        }

        private int QueryCountOf(Type type) => queryCounts.GetValueOrDefault(type);

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            events.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
