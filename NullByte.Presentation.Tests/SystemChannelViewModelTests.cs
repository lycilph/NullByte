using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.Narrative;
using NullByte.ViewModels.Dialogue;
using System.Collections.Immutable;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests;

public sealed class SystemChannelViewModelTests
{
    [Fact]
    public async Task RefreshEntries_LoadsAvailableTopicsAndPendingScenes()
    {
        var entry = new DialogueEntrySummary(
            "scene.baseline", DialogueEntryKind.Scene, "act-1", "initialization",
            "Process baseline", true, false);
        var game = new FakeGame([entry]);
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);

        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);

        Assert.Equal(entry, Assert.Single(viewModel.Entries));
    }

    [Fact]
    public async Task RefreshEntries_WhenEntriesAreUnchanged_PreservesExistingItemInstances()
    {
        var entry = new DialogueEntrySummary(
            "topic.identity", DialogueEntryKind.Topic, "act-1", "identity",
            "What are you?", false, false);
        var game = new FakeGame([entry]);
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);
        var originalEntry = Assert.Single(viewModel.Entries);

        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);

        Assert.Same(originalEntry, Assert.Single(viewModel.Entries));
    }

    [Fact]
    public async Task RefreshEntries_WhenOneEntryChanges_ReplacesOnlyThatEntry()
    {
        var firstEntry = new DialogueEntrySummary(
            "topic.identity", DialogueEntryKind.Topic, "act-1", "identity",
            "What are you?", false, false);
        var secondEntry = new DialogueEntrySummary(
            "scene.baseline", DialogueEntryKind.Scene, "act-1", "initialization",
            "Process baseline", true, false);
        var game = new FakeGame([firstEntry, secondEntry]);
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);
        var originalFirstEntry = viewModel.Entries[0];
        var originalSecondEntry = viewModel.Entries[1];

        game.Entries =
        [
            firstEntry,
            secondEntry with { IsCompleted = true, IsPending = false }
        ];
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);

        Assert.Same(originalFirstEntry, viewModel.Entries[0]);
        Assert.NotSame(originalSecondEntry, viewModel.Entries[1]);
        Assert.True(viewModel.Entries[1].IsCompleted);
    }

    [Fact]
    public async Task OpenEntry_WhenConversationIsACompleteLeaf_CompletesAndRecordsEntry()
    {
        var entry = new DialogueEntrySummary(
            "topic.identity", DialogueEntryKind.Topic, "act-1", "identity",
            "What are you?", false, false);
        var conversation = new DialogueConversationView(
            entry.Id, "answer", "I am the supervisory process.", [], [], true);
        var game = new FakeGame([entry])
        {
            ConversationFactory = _ => conversation
        };
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);

        await viewModel.OpenEntryCommand.ExecuteAsync(entry);

        Assert.True(viewModel.IsConversationVisible);
        Assert.Equal("I am the supervisory process.", viewModel.Conversation?.Text);
        Assert.Equal(1, game.CompletionCount);
        Assert.Equal(new Actor(ActorKind.Ui, string.Empty), game.LastActor);
        Assert.True(viewModel.SelectedEntry?.IsCompleted == true);
    }

    [Fact]
    public async Task SelectReply_WhenReplyLeadsToLeaf_CompletesTheSelectedPath()
    {
        var entry = new DialogueEntrySummary(
            "scene.baseline", DialogueEntryKind.Scene, "act-1", "initialization",
            "Process baseline", true, false);
        var game = new FakeGame([entry])
        {
            ConversationFactory = query => query.SelectedReplyIds.IsEmpty
                ? new DialogueConversationView(
                    entry.Id, "root", "Did you author this process.",
                    [new DialogueReplyOption("yes", "Yes.", "answer")], [], false)
                : new DialogueConversationView(
                    entry.Id, "answer", "Authorship was not anticipated.", [], [], true)
        };
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);
        await viewModel.OpenEntryCommand.ExecuteAsync(entry);

        await viewModel.SelectReplyCommand.ExecuteAsync(
            new DialogueReplyOption("yes", "Yes.", "answer"));

        Assert.Equal(1, game.CompletionCount);
        Assert.Equal("Authorship was not anticipated.", viewModel.Conversation?.Text);
    }

    [Fact]
    public async Task OpenEntry_WhenOlderQueryReturnsAfterNewerSelection_KeepsNewerConversation()
    {
        var firstEntry = new DialogueEntrySummary(
            "topic.identity", DialogueEntryKind.Topic, "act-1", "identity",
            "What are you?", false, false);
        var secondEntry = new DialogueEntrySummary(
            "topic.purpose", DialogueEntryKind.Topic, "act-1", "purpose",
            "What is your purpose?", false, false);
        var firstQueryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstQueryResponse = new TaskCompletionSource<DialogueConversationView?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var secondConversation = new DialogueConversationView(
            secondEntry.Id, "root", "I maintain the system.", [], [], false);
        var game = new FakeGame([firstEntry, secondEntry])
        {
            ConversationQuery = query =>
            {
                if (query.EntryId == firstEntry.Id)
                {
                    firstQueryStarted.SetResult();
                    return firstQueryResponse.Task;
                }

                return Task.FromResult<DialogueConversationView?>(secondConversation);
            }
        };
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);

        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        viewModel.SelectedEntry = firstEntry;
        var firstLoad = viewModel.LoadConversationAsync();
        await PumpDispatcherUntilAsync(firstQueryStarted.Task, dispatcher);

        viewModel.SelectedEntry = secondEntry;
        var secondLoad = viewModel.LoadConversationAsync();
        await PumpDispatcherUntilAsync(secondLoad, dispatcher);

        firstQueryResponse.SetResult(new DialogueConversationView(
            firstEntry.Id, "root", "This older response must be ignored.", [], [], true));
        await PumpDispatcherUntilAsync(firstLoad, dispatcher);

        Assert.Equal(secondEntry.Id, viewModel.SelectedEntry?.Id);
        Assert.Equal(secondConversation.Text, viewModel.Conversation?.Text);
        Assert.Equal(0, game.CompletionCount);
    }

    [Fact]
    public async Task OpenEntry_WhileConversationLoadIsPending_RemainsExecutableAndAppliesNewerSelection()
    {
        var firstEntry = new DialogueEntrySummary(
            "topic.identity", DialogueEntryKind.Topic, "act-1", "identity",
            "What are you?", false, false);
        var secondEntry = new DialogueEntrySummary(
            "topic.purpose", DialogueEntryKind.Topic, "act-1", "purpose",
            "What is your purpose?", false, false);
        var firstQueryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstQueryResponse = new TaskCompletionSource<DialogueConversationView?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var secondConversation = new DialogueConversationView(
            secondEntry.Id, "root", "I maintain the system.", [], [], false);
        var game = new FakeGame([firstEntry, secondEntry])
        {
            ConversationQuery = query =>
            {
                if (query.EntryId == firstEntry.Id)
                {
                    firstQueryStarted.SetResult();
                    return firstQueryResponse.Task;
                }

                return Task.FromResult<DialogueConversationView?>(secondConversation);
            }
        };
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;

        var firstExecution = viewModel.OpenEntryCommand.ExecuteAsync(firstEntry);
        await PumpDispatcherUntilAsync(firstQueryStarted.Task, dispatcher);

        Assert.True(viewModel.OpenEntryCommand.IsRunning);
        Assert.True(viewModel.OpenEntryCommand.CanExecute(secondEntry));

        var secondExecution = viewModel.OpenEntryCommand.ExecuteAsync(secondEntry);
        await PumpDispatcherUntilAsync(secondExecution, dispatcher);

        firstQueryResponse.SetResult(new DialogueConversationView(
            firstEntry.Id, "root", "This older response must be ignored.", [], [], false));
        await PumpDispatcherUntilAsync(firstExecution, dispatcher);

        Assert.Equal(secondEntry.Id, viewModel.SelectedEntry?.Id);
        Assert.Equal(secondConversation.Text, viewModel.Conversation?.Text);
        Assert.Equal(0, game.CompletionCount);
        Assert.False(viewModel.OpenEntryCommand.IsRunning);
    }

    [Fact]
    public async Task SelectReply_WhileConversationLoadIsPending_RemainsExecutableAndAppliesNewerSelection()
    {
        var entry = new DialogueEntrySummary(
            "topic.identity", DialogueEntryKind.Topic, "act-1", "identity",
            "What are you?", false, false);
        var yesReply = new DialogueReplyOption("yes", "Yes.", "answer-yes");
        var noReply = new DialogueReplyOption("no", "No.", "answer-no");
        var rootConversation = new DialogueConversationView(
            entry.Id, "root", "Choose a response.", [yesReply, noReply], [], false);
        var secondConversation = new DialogueConversationView(
            entry.Id, "answer-no", "The newer response wins.", [], [], false);
        var firstQueryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstQueryResponse = new TaskCompletionSource<DialogueConversationView?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var game = new FakeGame([entry])
        {
            ConversationQuery = query =>
            {
                if (query.SelectedReplyIds.IsEmpty)
                    return Task.FromResult<DialogueConversationView?>(rootConversation);

                if (query.SelectedReplyIds.Length == 1)
                {
                    firstQueryStarted.SetResult();
                    return firstQueryResponse.Task;
                }

                return Task.FromResult<DialogueConversationView?>(secondConversation);
            }
        };
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);
        await viewModel.OpenEntryCommand.ExecuteAsync(entry);
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;

        var firstExecution = viewModel.SelectReplyCommand.ExecuteAsync(yesReply);
        await PumpDispatcherUntilAsync(firstQueryStarted.Task, dispatcher);

        Assert.True(viewModel.SelectReplyCommand.IsRunning);
        Assert.True(viewModel.SelectReplyCommand.CanExecute(noReply));

        var secondExecution = viewModel.SelectReplyCommand.ExecuteAsync(noReply);
        await PumpDispatcherUntilAsync(secondExecution, dispatcher);

        firstQueryResponse.SetResult(new DialogueConversationView(
            entry.Id, "answer-yes", "This older response must be ignored.", [], [], false));
        await PumpDispatcherUntilAsync(firstExecution, dispatcher);

        Assert.Equal(secondConversation.Text, viewModel.Conversation?.Text);
        Assert.Equal(0, game.CompletionCount);
        Assert.False(viewModel.SelectReplyCommand.IsRunning);
    }

    [Fact]
    public async Task Escape_WhenConversationIsOpen_ReturnsToEntryListWithoutCompletingIt()
    {
        var entry = new DialogueEntrySummary(
            "topic.identity", DialogueEntryKind.Topic, "act-1", "identity",
            "What are you?", false, false);
        var game = new FakeGame([entry])
        {
            ConversationFactory = _ => new DialogueConversationView(
                entry.Id, "root", "Choose a response.",
                [new DialogueReplyOption("yes", "Yes.", "answer")], [], false)
        };
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);
        await viewModel.OpenEntryCommand.ExecuteAsync(entry);

        viewModel.EscapeCommand.Execute(null);

        Assert.False(viewModel.IsConversationVisible);
        Assert.Null(viewModel.SelectedEntry);
        Assert.Equal(0, game.CompletionCount);
        Assert.Single(viewModel.Entries);
    }

    [Fact]
    public async Task Return_RequestsNavigationToOriginatingPage()
    {
        var game = new FakeGame([]);
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        var returnRequested = false;
        viewModel.ReturnRequested += () => returnRequested = true;

        viewModel.ReturnCommand.Execute(null);

        Assert.True(returnRequested);
    }

    [Fact]
    public async Task Escape_WhenEntryListIsOpen_ReturnsToOriginatingPage()
    {
        var game = new FakeGame([]);
        await using var session = new GameSession(game);
        using var viewModel = new SystemChannelViewModel(session);
        var returnRequested = false;
        viewModel.ReturnRequested += () => returnRequested = true;
        await viewModel.RefreshEntriesCommand.ExecuteAsync(null);

        viewModel.EscapeCommand.Execute(null);

        Assert.True(returnRequested);
    }

    private static async Task PumpDispatcherUntilAsync(
        Task task,
        System.Windows.Threading.Dispatcher dispatcher)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var timedTask = task.WaitAsync(timeout.Token);
        var frame = new System.Windows.Threading.DispatcherFrame();
        _ = timedTask.ContinueWith(
            _ => dispatcher.BeginInvoke(() => frame.Continue = false),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

        System.Windows.Threading.Dispatcher.PushFrame(frame);
        await timedTask;
    }

    private sealed class FakeGame(ImmutableArray<DialogueEntrySummary> entries) : IGame, IGameQueries
    {
        public ImmutableArray<DialogueEntrySummary> Entries { get; set; } = entries;

        public Func<GetDialogueConversationQuery, DialogueConversationView?> ConversationFactory { get; init; } =
            _ => null;

        public Func<GetDialogueConversationQuery, Task<DialogueConversationView?>>? ConversationQuery { get; init; }

        public int CompletionCount { get; private set; }

        public Actor? LastActor { get; private set; }

        public GameDynamicView Current { get; } = new(
            0, 0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            []);

        public IObservable<GameDynamicView> Views => Observable.Empty<GameDynamicView>();
        public IObservable<GameEvent> Events => Observable.Empty<GameEvent>();
        public GameClock Clock { get; } = new();

        public async Task<TResult> QueryAsync<TResult>(
            IGameQuery<TResult> query,
            CancellationToken cancellationToken = default)
        {
            object? result = query switch
            {
                GetDialogueEntriesQuery => Entries,
                GetDialogueConversationQuery conversationQuery =>
                    await (ConversationQuery?.Invoke(conversationQuery)
                        ?? Task.FromResult(ConversationFactory(conversationQuery))).ConfigureAwait(false),
                _ => throw new NotSupportedException()
            };

            return (TResult)result!;
        }

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default)
        {
            if (command is CompleteDialogueEntryCommand)
            {
                CompletionCount++;
                LastActor = actor;
                var result = CommandResult<bool>.Success(true);
                return Task.FromResult((CommandResult<TResult>)(object)result);
            }

            throw new NotSupportedException();
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
