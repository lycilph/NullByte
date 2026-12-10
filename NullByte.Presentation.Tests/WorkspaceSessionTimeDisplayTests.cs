using System.Collections.Immutable;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Windows.Threading;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.GameRuntime.Time;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class WorkspaceSessionTimeDisplayTests
{
    [Fact]
    public async Task Construct_WithExistingSimulationTime_DisplaysInitialElapsedTime()
    {
        var game = new FakeGame(TimeSpan.FromHours(2) + TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(4));
        await using var session = new GameSession(game);
        using var display = new WorkspaceSessionTimeDisplay(session, Dispatcher.CurrentDispatcher);

        Assert.Equal("02:03:04", display.Display);
    }

    [Fact]
    public async Task GamePublishesView_WhenSimulationTimeChanges_UpdatesElapsedTime()
    {
        var game = new FakeGame(TimeSpan.FromMinutes(1));
        await using var session = new GameSession(game);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var display = new WorkspaceSessionTimeDisplay(session, dispatcher);

        game.SetSimulationTime(TimeSpan.FromMinutes(2) + TimeSpan.FromSeconds(15));
        game.PublishView();
        PumpDispatcher(dispatcher);

        Assert.Equal("00:02:15", display.Display);
    }

    [Fact]
    public async Task SessionReplaced_DisplaysReplacementTimeAndObservesReplacementViews()
    {
        var original = new FakeGame(TimeSpan.FromMinutes(1));
        var replacement = new FakeGame(TimeSpan.FromMinutes(7) + TimeSpan.FromSeconds(8));
        await using var session = new GameSession(original);
        var dispatcher = Dispatcher.CurrentDispatcher;
        using var display = new WorkspaceSessionTimeDisplay(session, dispatcher);

        await session.ReplaceAsync(replacement);

        Assert.Equal("00:07:08", display.Display);

        replacement.SetSimulationTime(TimeSpan.FromMinutes(9));
        replacement.PublishView();
        PumpDispatcher(dispatcher);

        Assert.Equal("00:09:00", display.Display);
    }

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeGame(TimeSpan initialSimulationTime) : IGame
    {
        private readonly Subject<GameDynamicView> views = new();

        public GameDynamicView Current { get; private set; } = CreateView();
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => Observable.Empty<GameEvent>();
        public GameClock Clock { get; private set; } = CreateClock(initialSimulationTime);

        public void SetSimulationTime(TimeSpan simulationTime) =>
            Clock = CreateClock(simulationTime);

        public void PublishView() => views.OnNext(Current);

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            return ValueTask.CompletedTask;
        }

        private static GameDynamicView CreateView() =>
            new(0, 0, ImmutableDictionary<string, double>.Empty,
                ImmutableDictionary<string, int>.Empty, []);

        private static GameClock CreateClock(TimeSpan simulationTime) =>
            new(new GameClockRestoreState(simulationTime, TimeSpan.Zero, 0, 1));
    }
}
