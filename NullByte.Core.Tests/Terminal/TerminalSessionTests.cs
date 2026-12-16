using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Views;
using NullByte.Core.Gameplay;
using NullByte.Core.Narrative;
using NullByte.Core.Terminal;
using NullByte.Domain;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Terminal;

public sealed class TerminalSessionTests
{
    [Fact]
    public void SubmitCommand_WhileBusy_RejectsAllTerminalCommands()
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
        Assert.Null(dispatcher.LastCommand);
    }

    [Fact]
    public void CancelActiveOperation_DelegatesToDispatcher()
    {
        var dispatcher = new RecordingDispatcher();
        using var session = new TerminalSession(dispatcher);

        session.CancelActiveOperation();

        Assert.Equal(1, dispatcher.CancellationRequests);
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
    public async Task ReplacingGame_RestoresStartupTranscriptAndClearsPreviousOutput()
    {
        var initialGame = new StubGame();
        await using var gameSession = new GameSession(initialGame);
        using var session = new TerminalSession(new RecordingDispatcher(), gameSession);
        session.AppendOutput(new TerminalOutputEntry("Output from the previous game."));
        var clearedCount = 0;
        var restoredEntries = new List<TerminalOutputEntry>();
        session.OutputCleared += () => clearedCount++;
        session.OutputAdded += restoredEntries.Add;

        await gameSession.ReplaceAsync(new StubGame());

        Assert.Equal(
            [
                "NULLBYTE SYSTEMS  /  INTERACTIVE ENVIRONMENT",
                "Terminal session initialized.",
                string.Empty,
                "Type 'help' to see available commands.",
                string.Empty
            ],
            session.Output.Select(entry => entry.Text));
        Assert.DoesNotContain(session.Output, entry => entry.Text == "Output from the previous game.");
        Assert.Equal(1, clearedCount);
        Assert.Equal(session.Output.Select(entry => entry.Text), restoredEntries.Select(entry => entry.Text));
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

    [Fact]
    public async Task PendingDialogueSceneNotice_IsPresentedWithoutAcknowledgingScene()
    {
        var initialView = new GameDynamicView(
            0,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray<GameOperationView>.Empty)
        {
            PendingDialogueSceneIds = ["scene.first-contact"],
            PendingDialogueSceneNotices =
            [
                new DialogueSceneNotice("scene.first-contact", "INCOMING TRANSMISSION  /  FIRST CONTACT")
            ]
        };
        var game = new StubGame(initialView);
        await using var gameSession = new GameSession(game);
        using var session = new TerminalSession(new RecordingDispatcher(), gameSession);

        game.PublishView(game.Current);

        Assert.Single(session.Output, entry =>
            entry.Text == "INCOMING TRANSMISSION  /  FIRST CONTACT" &&
            entry.Kind == TerminalOutputKind.Narrative);
        Assert.Equal(0, game.AcknowledgementCount);
    }

    [Fact]
    public async Task PendingNarrativeDelivery_IsPresentedAndAcknowledged()
    {
        var delivery = new NarrativeDelivery(
            "run:00000000000000000000000000000001:event.test",
            "event.test",
            "act1",
            "network",
            "Network scan complete.",
            NarrativeDeliveryScope.Run,
            1);
        var initialView = new GameDynamicView(
            0,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray<GameOperationView>.Empty)
        {
            PendingNarrativeDeliveries = [delivery]
        };
        var game = new StubGame(initialView);
        await using var gameSession = new GameSession(game);
        using var session = new TerminalSession(new RecordingDispatcher(), gameSession);

        var presentedEntry = Assert.Single(session.Output, entry =>
            entry.Text == delivery.Message && entry.Kind == TerminalOutputKind.Narrative);

        Assert.Equal(delivery.Id, presentedEntry.NarrativeDeliveryId);
        Assert.Equal(0, game.AcknowledgementCount);

        await session.AcknowledgeNarrativeDeliveryAsync(delivery.Id);
        var acknowledgedId = await game.NarrativeAcknowledged.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.Equal(delivery.Id, acknowledgedId);
        Assert.Equal(1, game.AcknowledgementCount);
    }

    [Fact]
    public async Task PendingDialogueSceneNoticeCausedByCommand_AppearsAfterCommandOutput()
    {
        var game = new StubGame();
        await using var gameSession = new GameSession(game);
        var dispatcher = new RecordingDispatcher
        {
            NextResult = TerminalResult.Continue(new TerminalOutputEntry("Hack completed."))
        };
        using var session = new TerminalSession(dispatcher, gameSession);
        dispatcher.DuringDispatch = () => game.PublishView(game.Current with
        {
            PendingDialogueSceneIds = ["scene.unlocked"],
            PendingDialogueSceneNotices =
            [
                new DialogueSceneNotice("scene.unlocked", "INCOMING TRANSMISSION  /  NEW OBJECTIVE")
            ]
        });

        session.SubmitCommand("hack");

        var transcript = session.Output;
        var commandOutputIndex = transcript.ToList().FindIndex(entry => entry.Text == "Hack completed.");
        var noticeIndex = transcript.ToList().FindIndex(entry =>
            entry.Text == "INCOMING TRANSMISSION  /  NEW OBJECTIVE");

        Assert.True(commandOutputIndex >= 0);
        Assert.True(noticeIndex > commandOutputIndex);
    }

    [Fact]
    public async Task NarrativeDeliveryCausedByCommand_AppearsAfterCommandOutput()
    {
        var game = new StubGame();
        await using var gameSession = new GameSession(game);
        var dispatcher = new RecordingDispatcher
        {
            NextResult = TerminalResult.Continue(new TerminalOutputEntry("Scan complete."))
        };
        using var session = new TerminalSession(dispatcher, gameSession);
        var delivery = new NarrativeDelivery(
            "run:00000000000000000000000000000001:event.scan",
            "event.scan",
            "act1",
            "network",
            "Network scan complete.",
            NarrativeDeliveryScope.Run,
            1);
        dispatcher.DuringDispatch = () => game.PublishView(new GameDynamicView(
            0,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray<GameOperationView>.Empty)
        {
            PendingNarrativeDeliveries = [delivery]
        });

        session.SubmitCommand("scan");

        var transcript = session.Output;
        var commandOutputIndex = transcript.ToList().FindIndex(entry => entry.Text == "Scan complete.");
        var narrativeIndex = transcript.ToList().FindIndex(entry => entry.Text == delivery.Message);

        Assert.True(commandOutputIndex >= 0);
        Assert.True(narrativeIndex > commandOutputIndex);
        Assert.Equal(0, game.AcknowledgementCount);

        await session.AcknowledgeNarrativeDeliveryAsync(delivery.Id);
        await game.NarrativeAcknowledged.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task NarrativeDeliveryDuringImmediateCommandOutput_IsPresentedAfterFinalOutput()
    {
        var game = new StubGame();
        await using var gameSession = new GameSession(game);
        var dispatcher = new RecordingDispatcher
        {
            NextResult = TerminalResult.Continue(
                new TerminalOutputEntry("Scanning connected servers...", TerminalOutputKind.System))
        };
        using var session = new TerminalSession(dispatcher, gameSession);
        var delivery = new NarrativeDelivery(
            "run:00000000000000000000000000000001:event.scan",
            "event.scan",
            "act1",
            "network",
            "Network scan complete.",
            NarrativeDeliveryScope.Run,
            1);

        dispatcher.SetAsyncOutputPending(true);
        session.SubmitCommand("scan");
        game.PublishView(new GameDynamicView(
            0,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray<GameOperationView>.Empty)
        {
            PendingNarrativeDeliveries = [delivery]
        });

        Assert.DoesNotContain(session.Output, entry => entry.Text == delivery.Message);

        dispatcher.Publish(new TerminalOutputEntry("  n00dles"));
        dispatcher.SetAsyncOutputPending(false);

        var transcript = session.Output;
        var finalOutputIndex = transcript.ToList().FindIndex(entry => entry.Text == "  n00dles");
        var narrativeIndex = transcript.ToList().FindIndex(entry => entry.Text == delivery.Message);

        Assert.True(finalOutputIndex >= 0);
        Assert.True(narrativeIndex > finalOutputIndex);
        Assert.Equal(0, game.AcknowledgementCount);

        await session.AcknowledgeNarrativeDeliveryAsync(delivery.Id);
        await game.NarrativeAcknowledged.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);
    }

    private sealed class RecordingDispatcher : IRoutineDispatcher
    {
        public event Action<TerminalOutputEntry>? OutputProduced;
        public event Action<TerminalOperationProgress?>? OperationProgressChanged;
        public event Action<bool>? AsyncOutputPendingChanged;
        public TerminalOperationProgress? ActiveOperation { get; private set; }
        public int CancellationRequests { get; private set; }

        public void CancelActiveOperation() => CancellationRequests++;

        public Task<CompletionResult> CompleteAsync(
            string input,
            int cursorPosition,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new CompletionResult(0, 0, []));

        public string? LastCommand { get; private set; }
        public TerminalResult NextResult { get; set; } = TerminalResult.Continue();
        public Action? DuringDispatch { get; set; }

        public void SetOperation(TerminalOperationProgress? operation)
        {
            ActiveOperation = operation;
            OperationProgressChanged?.Invoke(operation);
        }

        public void SetAsyncOutputPending(bool isPending) =>
            AsyncOutputPendingChanged?.Invoke(isPending);

        public TerminalResult Dispatch(string command)
        {
            LastCommand = command;
            DuringDispatch?.Invoke();
            return NextResult;
        }

        public void Publish(TerminalOutputEntry entry) => OutputProduced?.Invoke(entry);
    }

    private sealed class StubGame : IGame
    {
        private readonly TestObservable<GameEvent> events = new();
        private readonly TestObservable<GameDynamicView> views = new();
        private GameDynamicView current;

        public StubGame(GameDynamicView? current = null)
        {
            this.current = current ?? new GameDynamicView(
                0, 0,
                ImmutableDictionary<string, double>.Empty,
                ImmutableDictionary<string, int>.Empty,
                ImmutableArray<GameOperationView>.Empty);
        }

        public GameDynamicView Current => current;
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => events;
        public GameClock Clock { get; } = new();
        public TaskCompletionSource<string> NarrativeAcknowledged { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int AcknowledgementCount { get; private set; }

        public void Publish(GameEvent gameEvent) => events.Publish(gameEvent);
        public void PublishView(GameDynamicView view)
        {
            current = view;
            views.Publish(view);
        }

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default)
        {
            if (command is not AcknowledgeNarrativeDeliveryCommand acknowledgement)
                throw new NotSupportedException();

            AcknowledgementCount++;
            current = current with
            {
                PendingNarrativeDeliveries = current.PendingNarrativeDeliveries
                    .Where(item => item.Id != acknowledgement.DeliveryId)
                    .ToImmutableArray()
            };
            views.Publish(current);
            NarrativeAcknowledged.TrySetResult(acknowledgement.DeliveryId);
            return Task.FromResult(CommandResult<TResult>.Success((TResult)(object)true));
        }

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
