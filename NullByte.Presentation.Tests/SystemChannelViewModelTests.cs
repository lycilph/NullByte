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

    private sealed class FakeGame(ImmutableArray<DialogueEntrySummary> entries) : IGame, IGameQueries
    {
        public ImmutableArray<DialogueEntrySummary> Entries { get; set; } = entries;

        public Func<GetDialogueConversationQuery, DialogueConversationView?> ConversationFactory { get; init; } =
            _ => null;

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

        public Task<TResult> QueryAsync<TResult>(
            IGameQuery<TResult> query,
            CancellationToken cancellationToken = default)
        {
            object? result = query switch
            {
                GetDialogueEntriesQuery => Entries,
                GetDialogueConversationQuery conversationQuery => ConversationFactory(conversationQuery),
                _ => throw new NotSupportedException()
            };

            return Task.FromResult((TResult)result!);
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
