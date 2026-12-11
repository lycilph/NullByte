using System.Collections.Immutable;
using System.Reactive.Subjects;
using System.Windows.Threading;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class FactionsPageViewModelTests
{
    [Fact]
    public void FactionItemViewModel_Update_ProjectsMembershipAndAvailableWork()
    {
        var item = new FactionItemViewModel(CreateView(isInvited: true, isJoined: false, "Hacking"));

        Assert.Equal("Invitation received", item.MembershipStatus);
        Assert.True(item.CanJoin);
        Assert.False(item.CanStartHackingWork);
        Assert.True(item.HasHackingWork);
        Assert.False(item.HasFieldWork);

        item.Update(CreateView(isInvited: false, isJoined: true, "Hacking", "Field"));

        Assert.Equal("Member", item.MembershipStatus);
        Assert.False(item.CanJoin);
        Assert.True(item.CanStartHackingWork);
        Assert.True(item.CanStartFieldWork);
        Assert.False(item.CanStartSecurityWork);
    }

    [Fact]
    public async Task Activate_ReputationChangesInDynamicView_UpdatesSelectedFactionReputation()
    {
        var game = new FakeGame();
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var viewModel = new FactionsPageViewModel(session);

        viewModel.Activate();
        PumpDispatcher(dispatcher);

        Assert.Equal(10, viewModel.SelectedFaction?.Reputation);

        game.SetFactionReputation("ghostline", 42.5);
        game.PublishView();
        PumpDispatcher(dispatcher);

        Assert.Equal(42.5, viewModel.SelectedFaction?.Reputation);
    }

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private static FactionStandingView CreateView(bool isInvited, bool isJoined, params string[] workKinds) =>
        new(
            "ghostline",
            "Ghostline",
            "A faction description.",
            isInvited,
            isJoined,
            125,
            4,
            "Hacking level 10",
            workKinds.ToImmutableArray());

    private sealed class FakeGame : IGame, IGameQueries
    {
        private readonly Subject<GameDynamicView> views = new();

        public GameDynamicView Current { get; private set; } = CreateView(ImmutableDictionary<string, double>.Empty);
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => System.Reactive.Linq.Observable.Empty<GameEvent>();
        public GameClock Clock { get; } = new();

        public void SetFactionReputation(string factionId, double reputation) =>
            Current = CreateView(ImmutableDictionary<string, double>.Empty.Add(factionId, reputation));

        public void PublishView() => views.OnNext(Current);

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default) =>
            Task.FromResult(CommandResult<TResult>.Success(default!));

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default)
        {
            if (query is GetFactionStateQuery)
            {
                var view = new FactionStateView(ImmutableArray.Create(
                    new FactionStandingView("ghostline", "Ghostline", "A faction description.", false, true, 10, 0, "None", ImmutableArray.Create("Hacking"))));
                return Task.FromResult((TResult)(object)view);
            }

            throw new NotSupportedException(query.GetType().Name);
        }

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            return ValueTask.CompletedTask;
        }

        private static GameDynamicView CreateView(ImmutableDictionary<string, double> factionReputation) =>
            new(0, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, [], factionReputation: factionReputation);
    }
}
