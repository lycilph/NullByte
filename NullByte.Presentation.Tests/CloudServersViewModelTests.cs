using System.Collections.Immutable;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reactive.Subjects;
using System.Windows.Threading;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class CloudServersViewModelTests
{
    [Fact]
    public async Task Activate_WithUnchangedRamTiers_KeepsFirstTierSelected()
    {
        var game = new FakeGame([8, 16, 32, 64, 128, 256]);
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new CloudServersViewModel(session);
        var collectionActions = new List<NotifyCollectionChangedAction>();
        viewModel.RamTiers.CollectionChanged += (_, args) => collectionActions.Add(args.Action);

        viewModel.Activate();
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);

        Assert.Equal(8, viewModel.SelectedRamTier);
        Assert.Equal(viewModel.RamTiers[0], viewModel.SelectedRamTier);
        // Clearing the bound ItemsSource empties the ComboBox selection, so an
        // unchanged tier list must not be rebuilt.
        Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, collectionActions);
    }

    [Fact]
    public async Task Activate_WhenQueriedTiersExcludeSelectedTier_SelectsFirstTier()
    {
        var game = new FakeGame([16, 32, 64]);
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new CloudServersViewModel(session);

        viewModel.Activate();
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);

        Assert.Equal([16, 32, 64], viewModel.RamTiers);
        Assert.Equal(16, viewModel.SelectedRamTier);
    }

    [Fact]
    public async Task Activate_WhenTiersChangeButStillContainSelection_RenotifiesSelection()
    {
        var game = new FakeGame([4, 8, 16]);
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new CloudServersViewModel(session);
        var changedProperties = new List<string?>();
        ((INotifyPropertyChanged)viewModel).PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        viewModel.Activate();
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);

        Assert.Equal(8, viewModel.SelectedRamTier);
        Assert.Contains(nameof(CloudServersViewModel.SelectedRamTier), changedProperties);
    }


    [Fact]
    public async Task Activate_WhenHostnameSortOrderChanges_PreservesRenameDraftWithItsServer()
    {
        var firstServerId = Guid.NewGuid();
        var secondServerId = Guid.NewGuid();
        var game = new FakeGame(
            [8, 16, 32, 64, 128, 256],
            new CloudServerView(firstServerId, "alpha", 8, 16, 100m),
            new CloudServerView(secondServerId, "beta", 8, 16, 100m));
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new CloudServersViewModel(session);

        viewModel.Activate();
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);

        var firstServerItem = Assert.Single(viewModel.Servers, item => item.Id == firstServerId);
        var secondServerItem = Assert.Single(viewModel.Servers, item => item.Id == secondServerId);
        firstServerItem.NewHostname = "unsaved draft";

        viewModel.Deactivate();
        game.SetServers(
            new CloudServerView(secondServerId, "beta", 8, 16, 100m),
            new CloudServerView(firstServerId, "zulu", 8, 16, 100m));
        viewModel.Activate();
        PumpDispatcher(dispatcher);
        PumpDispatcher(dispatcher);

        Assert.Collection(
            viewModel.Servers,
            item => Assert.Same(secondServerItem, item),
            item => Assert.Same(firstServerItem, item));
        Assert.Equal("unsaved draft", firstServerItem.NewHostname);
        Assert.Equal("zulu", firstServerItem.Hostname);
    }

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeGame : IGame, IGameQueries
    {
        private readonly int[] ramTiers;
        private readonly Subject<GameDynamicView> views = new();
        private readonly Subject<GameEvent> events = new();
        private CloudServerView[] servers;

        public FakeGame(int[] ramTiers, params CloudServerView[] servers)
        {
            this.ramTiers = ramTiers;
            this.servers = servers;
        }

        public void SetServers(params CloudServerView[] updatedServers) => servers = updatedServers;

        public GameDynamicView Current { get; } =
            new(1_000m, 1, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => events;
        public GameClock Clock { get; } = new();

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default) =>
            query switch
            {
                GetCloudServersQuery => Task.FromResult((TResult)(object)new CloudServersView(
                    0,
                    5,
                    ramTiers.ToImmutableArray(),
                    ramTiers.Select(_ => (decimal?)100m).ToImmutableArray(),
                    servers.ToImmutableArray())),
                _ => throw new NotSupportedException(query.GetType().Name)
            };

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            events.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
