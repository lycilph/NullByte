using NullByte.Core.Contracts;
using NullByte.Core.Content;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class SystemChannelViewModelTests
{
    private static readonly DialogueEntrySummaryQueryResult Pending =
        new("scene", DialogueEntryKind.Scene, "Act I", "identity", "Transmission", true, false);

    [Fact]
    public async Task SelectReply_WhenPathCompletes_RecordsOnlyTheSelectedPath()
    {
        var game = new FakeGame();
        var recorded = false;
        game.QueryHandler = query => query switch
        {
            GetDialogueEntriesQuery => new DialogueEntriesQueryResult([recorded
                ? Pending with { IsPending = false, IsCompleted = true }
                : Pending]),
            GetDialogueConversationQuery conversation when conversation.SelectedReplyIds.IsDefaultOrEmpty =>
                new DialogueConversationQueryResult("scene", "root", "Question", [new("yes", "Yes", null)], ["Context"], false),
            GetDialogueConversationQuery =>
                new DialogueConversationQueryResult("scene", "root", "Answer", [], [], true),
            _ => throw new NotSupportedException()
        };
        game.SendHandler = (command, actor) =>
        {
            var complete = Assert.IsType<CompleteDialogueEntryCommand>(command);
            Assert.Equal(["yes"], complete.SelectedReplyIds);
            Assert.Equal(Actor.Ui, actor);
            recorded = true;
            return Task.FromResult<object?>(CommandResult<bool>.Success(true));
        };
        using var channel = new SystemChannelViewModel(game, new ImmediateDispatcher());
        await channel.ActivateAsync();
        await channel.OpenEntryCommand.ExecuteAsync(Pending);
        Assert.Equal("Question", channel.Conversation?.Text);
        Assert.Empty(game.SentCommands);

        await channel.SelectReplyCommand.ExecuteAsync(new DialogueReplyOptionQueryResult("yes", "Yes", null));

        Assert.True(recorded);
        Assert.Equal("Answer", channel.Conversation?.Text);
        Assert.Equal("Conversation recorded.", channel.Status);
        Assert.True(Assert.Single(channel.Entries).IsCompleted);
    }

    [Fact]
    public async Task OpenEntry_WhenReplayingCompletedScene_DoesNotRecordAgain()
    {
        var completed = Pending with { IsPending = false, IsCompleted = true };
        var game = new FakeGame
        {
            QueryHandler = query => query switch
            {
                GetDialogueEntriesQuery => new DialogueEntriesQueryResult([completed]),
                GetDialogueConversationQuery => new DialogueConversationQueryResult("scene", "root", "Replay", [], [], true),
                _ => throw new NotSupportedException()
            }
        };
        using var channel = new SystemChannelViewModel(game, new ImmediateDispatcher());
        await channel.ActivateAsync();
        await channel.OpenEntryCommand.ExecuteAsync(completed);
        Assert.Equal("Replay", channel.Conversation?.Text);
        Assert.Empty(game.SentCommands);
    }

    [Fact]
    public async Task Activate_WhenSessionIsReplaced_DropsOldConversationAndReloadsEntries()
    {
        var topic = Pending with { Kind = DialogueEntryKind.Topic, IsPending = false };
        var first = new FakeGame
        {
            QueryHandler = query => query switch
            {
                GetDialogueEntriesQuery => new DialogueEntriesQueryResult([topic]),
                GetDialogueConversationQuery => new DialogueConversationQueryResult("scene", "root", "Old", [new("a", "A", null)], [], false),
                _ => throw new NotSupportedException()
            }
        };
        var second = new FakeGame
        {
            QueryHandler = query => query is GetDialogueEntriesQuery
                ? new DialogueEntriesQueryResult([])
                : throw new NotSupportedException()
        };
        using var session = new GameSession(first);
        using var channel = new SystemChannelViewModel(session, new ImmediateDispatcher());
        await channel.ActivateAsync();
        await channel.OpenEntryCommand.ExecuteAsync(topic);
        Assert.True(channel.IsConversationVisible);
        session.Replace(second);
        Assert.False(channel.IsConversationVisible);
        Assert.Empty(channel.Entries);
    }
}
