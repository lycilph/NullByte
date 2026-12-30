using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class TerminalOperationViewModelTests
{
    private static OperationView Operation(long id, Actor owner, double progress) =>
        new(id, "hack", "n00dles", 1, owner, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4), progress);

    [Fact]
    public void Apply_TerminalOperation_ShowsProgressThenHides()
    {
        var game = new FakeGame();
        using var viewModel = new TerminalOperationViewModel(game, new ImmediateDispatcher());

        game.Publish(FakeGame.CreateView(operations: [Operation(1, Actor.Terminal, 0.25)]));

        Assert.True(viewModel.IsActive);
        Assert.Equal("HACK IN PROGRESS", viewModel.Heading);
        Assert.Equal("HACK  /  n00dles", viewModel.Description);
        Assert.Equal(25d, viewModel.ProgressPercent);

        game.Publish(FakeGame.CreateView());

        Assert.False(viewModel.IsActive);
    }

    [Fact]
    public void Apply_ScriptOperationOnly_StaysHidden()
    {
        var game = new FakeGame();
        using var viewModel = new TerminalOperationViewModel(game, new ImmediateDispatcher());

        game.Publish(FakeGame.CreateView(operations: [Operation(1, Actor.Script("test"), 0.5)]));

        Assert.False(viewModel.IsActive);
    }

    [Fact]
    public async Task Cancel_ActiveOperation_CancelsTerminalOperation()
    {
        var game = new FakeGame
        {
            SendHandler = (_, _) => Task.FromResult<object?>(CommandResult<bool>.Success(true))
        };
        using var viewModel = new TerminalOperationViewModel(game, new ImmediateDispatcher());
        game.Publish(FakeGame.CreateView(operations:
        [
            Operation(1, Actor.Script("test"), 0.5),
            Operation(2, Actor.Terminal, 0.1)
        ]));

        await viewModel.CancelCommand.ExecuteAsync(null);

        var sent = Assert.Single(game.SentCommands);
        Assert.Equal(Actor.Terminal, sent.Actor);
        Assert.Equal(2, Assert.IsType<CancelOperationCommand>(sent.Command).OperationId);
    }
}
