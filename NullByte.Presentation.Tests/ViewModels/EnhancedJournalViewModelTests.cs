using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class EnhancedJournalViewModelTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void Constructor_ListsEntriesInOrderWithUnseenMarkers()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(narrative:
        [
            new NarrativeEntryView(1, "entries.first", "First entry.", ProgressionScope.Permanent, false),
            new NarrativeEntryView(2, "entries.second", "Second entry.", ProgressionScope.Run, true)
        ]));

        using var viewModel = new EnhancedJournalViewModel(game, new ImmediateDispatcher());

        Assert.Collection(
            viewModel.Entries,
            entry =>
            {
                Assert.Equal(1, entry.EntryId);
                Assert.Equal("First entry.", entry.Text);
                Assert.Equal(ProgressionScope.Permanent, entry.Scope);
                Assert.True(entry.IsUnseen);
            },
            entry =>
            {
                Assert.Equal(2, entry.EntryId);
                Assert.Equal("Second entry.", entry.Text);
                Assert.Equal(ProgressionScope.Run, entry.Scope);
                Assert.False(entry.IsUnseen);
            });
        Assert.True(viewModel.HasUnseenEntries);
    }

    [Fact]
    public async Task MarkSeenAsync_MarksUnseenEntriesAsUiActorAndUpdatesFromView()
    {
        var game = new FakeGame();
        var narrative = new[]
        {
            new NarrativeEntryView(1, "entries.first", "First entry.", ProgressionScope.Permanent, false),
            new NarrativeEntryView(2, "entries.second", "Second entry.", ProgressionScope.Run, false),
            new NarrativeEntryView(3, "entries.third", "Third entry.", ProgressionScope.Permanent, true)
        };
        game.Publish(FakeGame.CreateView(narrative: [.. narrative]));
        game.SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true));
        using var viewModel = new EnhancedJournalViewModel(game, new ImmediateDispatcher());

        await viewModel.MarkSeenAsync(TestCancellation);

        Assert.Equal(2, game.SentCommands.Count);
        Assert.All(game.SentCommands, command => Assert.Equal(Actor.Ui, command.Actor));
        Assert.Equal(1, Assert.IsType<MarkNarrativeSeenCommand>(game.SentCommands[0].Command).EntryId);
        Assert.Equal(2, Assert.IsType<MarkNarrativeSeenCommand>(game.SentCommands[1].Command).EntryId);

        game.Publish(FakeGame.CreateView(narrative:
        [
            narrative[0] with { Seen = true },
            narrative[1] with { Seen = true },
            narrative[2]
        ]));

        Assert.False(viewModel.HasUnseenEntries);
        Assert.All(viewModel.Entries, entry => Assert.False(entry.IsUnseen));

        await viewModel.MarkSeenAsync(TestCancellation);
        Assert.Equal(2, game.SentCommands.Count);
    }

    [Fact]
    public void EntryCount_WhenNarrativeUpdates_TracksEntryTotalForViewBindings()
    {
        var game = new FakeGame();
        using var viewModel = new EnhancedJournalViewModel(game, new ImmediateDispatcher());
        Assert.Equal(0, viewModel.EntryCount);

        game.Publish(FakeGame.CreateView(narrative:
        [
            new NarrativeEntryView(1, "entries.first", "First entry.", ProgressionScope.Permanent, false),
            new NarrativeEntryView(2, "entries.second", "Second entry.", ProgressionScope.Run, true)
        ]));
        Assert.Equal(2, viewModel.EntryCount);

        game.Publish(FakeGame.CreateView(narrative: []));
        Assert.Equal(0, viewModel.EntryCount);
    }

    [Fact]
    public async Task MarkSeenAsync_WhenRejected_ReportsStatus()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(narrative:
        [
            new NarrativeEntryView(1, "entries.first", "First entry.", ProgressionScope.Permanent, false)
        ]));
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<bool>.Rejected("narrative-entry-not-found", "Missing entry."));
        using var viewModel = new EnhancedJournalViewModel(game, new ImmediateDispatcher());

        await viewModel.MarkSeenAsync(TestCancellation);

        Assert.Equal("Missing entry.", viewModel.Status);
    }
}
