using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;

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
            new NarrativeEntryView(1, "entries.first", "First entry.", Lifetime.Permanent, false),
            new NarrativeEntryView(2, "entries.second", "Second entry.", Lifetime.Run, true)
        ]));

        using var viewModel = new EnhancedJournalViewModel(game, new ImmediateDispatcher());

        Assert.Collection(
            viewModel.Entries,
            entry =>
            {
                Assert.Equal(1, entry.EntryId);
                Assert.Equal("First entry.", entry.Text);
                Assert.Equal(Lifetime.Permanent, entry.Lifetime);
                Assert.True(entry.IsUnseen);
            },
            entry =>
            {
                Assert.Equal(2, entry.EntryId);
                Assert.Equal("Second entry.", entry.Text);
                Assert.Equal(Lifetime.Run, entry.Lifetime);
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
            new NarrativeEntryView(1, "entries.first", "First entry.", Lifetime.Permanent, false),
            new NarrativeEntryView(2, "entries.second", "Second entry.", Lifetime.Run, false),
            new NarrativeEntryView(3, "entries.third", "Third entry.", Lifetime.Permanent, true)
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
            new NarrativeEntryView(1, "entries.first", "First entry.", Lifetime.Permanent, false),
            new NarrativeEntryView(2, "entries.second", "Second entry.", Lifetime.Run, true)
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
            new NarrativeEntryView(1, "entries.first", "First entry.", Lifetime.Permanent, false)
        ]));
        game.SendHandler = (_, _) => Task.FromResult<object?>(
            CommandResult<bool>.Rejected("narrative-entry-not-found", "Missing entry."));
        using var viewModel = new EnhancedJournalViewModel(game, new ImmediateDispatcher());

        await viewModel.MarkSeenAsync(TestCancellation);

        Assert.Equal("Missing entry.", viewModel.Status);
    }
}
