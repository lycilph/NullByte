using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Interfaces.Classic.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class OperationsViewModelTests
{
    [Fact]
    public void Constructor_WhenNoOperations_UsesEmptyMessage()
    {
        var game = new FakeGame();

        using var viewModel = new OperationsViewModel(game, new ImmediateDispatcher());

        Assert.Equal("No active operations", viewModel.OperationsText);
    }

    [Fact]
    public void Dispose_WithQueuedViewUpdate_DropsThePendingUpdate()
    {
        var game = new FakeGame();
        var dispatcher = new QueuedDispatcher();
        using var viewModel = new OperationsViewModel(game, dispatcher);
        var original = viewModel.OperationsText;
        game.Publish(FakeGame.CreateView(operations:
        [
            new OperationView(
                1,
                "hack",
                "n00dles",
                2,
                Actor.Terminal,
                TimeSpan.FromMilliseconds(1500),
                TimeSpan.FromSeconds(3),
                0.5d)
        ]));

        viewModel.Dispose();
        dispatcher.RunAll();

        Assert.Equal(original, viewModel.OperationsText);
    }

    [Fact]
    public void Publish_WhenOperationActive_FormatsOperationLine()
    {
        var game = new FakeGame();
        using var viewModel = new OperationsViewModel(game, new ImmediateDispatcher());
        var operation = new OperationView(
            1,
            "hack",
            "n00dles",
            2,
            Actor.Terminal,
            TimeSpan.FromMilliseconds(1500),
            TimeSpan.FromSeconds(3),
            0.5d);

        game.Publish(FakeGame.CreateView(operations: [operation]));

        Assert.Equal("#1 hack n00dles (2 threads) 1.5s / 3.0s (50%)", viewModel.OperationsText);
    }
}
