using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests;

public sealed class DarkWebPageViewModelTests
{
    [Fact]
    public void SortByPrice_ProgramsHaveDifferentPricesAndEqualPrices_OrdersByPriceThenName()
    {
        var programs = new[]
        {
            CreateProgram("expensive", "Expensive", 500m),
            CreateProgram("beta", "Beta", 100m),
            CreateProgram("cheap", "Cheap", 50m),
            CreateProgram("alpha", "Alpha", 100m)
        };

        var sorted = ProgramOfferViewModel.SortByPrice(programs).ToArray();

        Assert.Equal(["cheap", "alpha", "beta", "expensive"], sorted.Select(program => program.Id));
    }

    [Fact]
    public async Task Constructor_WithoutActivation_DoesNotQueryProgramCatalog()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        using var viewModel = new DarkWebPageViewModel(session);

        Assert.Equal(0, game.CatalogQueryCount);
        Assert.Empty(viewModel.Programs);
    }

    [Fact]
    public async Task Activate_LoadsCatalogAndFollowsPlayerMoneyUntilDeactivated()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new DarkWebPageViewModel(session);

        viewModel.Activate();
        PumpDispatcher(dispatcher);

        Assert.Equal(1, game.CatalogQueryCount);
        Assert.Single(viewModel.Programs);
        Assert.Equal(100m, viewModel.PlayerMoney);

        game.SetPlayerMoney(250m);
        game.PublishView();
        PumpDispatcher(dispatcher);
        Assert.Equal(250m, viewModel.PlayerMoney);

        viewModel.Deactivate();
        game.SetPlayerMoney(999m);
        game.PublishView();
        PumpDispatcher(dispatcher);
        Assert.Equal(250m, viewModel.PlayerMoney);
    }

    [Fact]
    public async Task SessionReplacement_WhileActive_ReloadsCatalogAndFollowsReplacementGame()
    {
        var original = new FakeGame();
        var replacement = new FakeGame();
        replacement.SetPlayerMoney(500m);
        await using var session = new GameSession(original);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new DarkWebPageViewModel(session);
        viewModel.Activate();
        PumpDispatcherUntil(dispatcher, () =>
            original.CatalogQueryCount == 1 && viewModel.Programs.Count == 1 && viewModel.PlayerMoney == 100m);

        await session.ReplaceAsync(replacement);
        PumpDispatcherUntil(dispatcher, () =>
            replacement.CatalogQueryCount == 1 && viewModel.PlayerMoney == 500m);

        replacement.SetPlayerMoney(750m);
        replacement.PublishView();
        PumpDispatcherUntil(dispatcher, () => viewModel.PlayerMoney == 750m);
    }

    private static void PumpDispatcherUntil(Dispatcher dispatcher, Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            if (timeout.IsCancellationRequested)
                throw new TimeoutException("Timed out waiting for the dispatcher condition.");
            PumpDispatcher(dispatcher);
            Thread.Sleep(1);
        }
    }

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static ProgramOfferViewModel CreateProgram(string id, string name, decimal price) =>
        new(id, name, string.Empty, price, false, _ => Task.CompletedTask);

    private sealed class FakeGame : IGame, IGameQueries
    {
        private readonly Subject<GameDynamicView> views = new();

        public int CatalogQueryCount { get; private set; }

        public GameDynamicView Current { get; private set; } = CreateView(100m);
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => Observable.Empty<GameEvent>();
        public GameClock Clock { get; } = new();

        public void SetPlayerMoney(decimal money) => Current = CreateView(money);

        public void PublishView() => views.OnNext(Current);

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default)
        {
            if (query is GetProgramCatalogQuery)
            {
                CatalogQueryCount++;
                var offers = ImmutableArray.Create(new ProgramListingView("tool", "Tool", "A tool.", 50m, false));
                return Task.FromResult((TResult)(object)offers);
            }

            throw new NotSupportedException(query.GetType().Name);
        }

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            return ValueTask.CompletedTask;
        }

        private static GameDynamicView CreateView(decimal money) =>
            new(money, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);
    }
}
