using System.Collections.Immutable;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Views;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.Terminal;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalSessionTests
{
    [Fact]
    public void SubmitCommand_WhileBusy_RejectsCommandsExceptCancel()
    {
        var dispatcher = new RecordingDispatcher();
        using var session = new TerminalSession(dispatcher);
        var stateChanges = 0;
        session.OperationStateChanged += () => stateChanges++;
        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.25));

        session.SubmitCommand("status");
        session.SubmitCommand("cancel");

        Assert.True(session.IsBusy);
        Assert.Equal(0.25, session.ActiveOperation!.Progress);
        Assert.Equal(1, stateChanges);
        Assert.Equal("cancel", dispatcher.LastCommand);
    }

    [Fact]
    public void DispatcherOutputProduced_AfterSubmission_AppendsToTerminalTranscript()
    {
        var dispatcher = new RecordingDispatcher();
        using var session = new TerminalSession(dispatcher);
        var added = new List<TerminalOutputEntry>();
        session.OutputAdded += added.Add;

        dispatcher.Publish(new TerminalOutputEntry("Operation completed."));

        Assert.Equal("Operation completed.", session.Output[^1].Text);
        Assert.Equal("Operation completed.", Assert.Single(added).Text);
    }

    [Fact]
    public void SubmitCommand_EditResult_RaisesEditorOpenRequest()
    {
        var dispatcher = new RecordingDispatcher
        {
            NextResult = TerminalResult.OpenFileInEditor("scripts/tool.cs")
        };
        using var session = new TerminalSession(dispatcher);
        string? requestedPath = null;
        session.EditorOpenRequested += path => requestedPath = path;

        session.SubmitCommand("edit scripts/tool.cs");

        Assert.Equal("scripts/tool.cs", requestedPath);
    }

    [Fact]
    public async Task GameLocationAndDirectoryChangedEvents_UpdatePrompt()
    {
        var game = new StubGame();
        await using var gameSession = new GameSession(game);
        using var session = new TerminalSession(new RecordingDispatcher(), gameSession);

        Assert.Equal("guest@nullbyte $ ", session.Prompt);

        game.Publish(new PlayerLocationChangedEvent(1, "foodnstuff", true));
        Assert.Equal("root@foodnstuff $ ", session.Prompt);

        game.Publish(new WorkingDirectoryChangedEvent(2, "scripts"));
        Assert.Equal("root@foodnstuff:/scripts $ ", session.Prompt);

        game.Publish(new PlayerLocationChangedEvent(3, "foodnstuff", false));
        Assert.Equal("guest@foodnstuff:/scripts $ ", session.Prompt);
    }

    private sealed class RecordingDispatcher : ICommandDispatcher
    {
        public event Action<TerminalOutputEntry>? OutputProduced;
        public event Action<TerminalOperationProgress?>? OperationProgressChanged;
        public TerminalOperationProgress? ActiveOperation { get; private set; }

        public Task<CompletionResult> CompleteAsync(
            string input,
            int cursorPosition,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CompletionResult(0, 0, []));

        public string? LastCommand { get; private set; }
        public TerminalResult NextResult { get; set; } = TerminalResult.Continue();

        public void SetOperation(TerminalOperationProgress? operation)
        {
            ActiveOperation = operation;
            OperationProgressChanged?.Invoke(operation);
        }

        public TerminalResult Dispatch(string command)
        {
            LastCommand = command;
            return NextResult;
        }

        public void Publish(TerminalOutputEntry entry) => OutputProduced?.Invoke(entry);
    }

    private sealed class StubGame : IGame
    {
        private readonly TestObservable<GameEvent> events = new();

        public GameDynamicView Current { get; } = new(
            0, 0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray<GameOperationView>.Empty);
        public IObservable<GameDynamicView> Views { get; } = new TestObservable<GameDynamicView>();
        public IObservable<GameEvent> Events => events;
        public GameClock Clock { get; } = new();

        public void Publish(GameEvent gameEvent) => events.Publish(gameEvent);

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class TestObservable<T> : IObservable<T>
    {
        private readonly List<IObserver<T>> observers = [];

        public IDisposable Subscribe(IObserver<T> observer)
        {
            observers.Add(observer);
            return new Subscription(() => observers.Remove(observer));
        }

        public void Publish(T value)
        {
            foreach (var observer in observers.ToArray())
                observer.OnNext(value);
        }

        private sealed class Subscription(Action dispose) : IDisposable
        {
            public void Dispose() => dispose();
        }
    }
}
