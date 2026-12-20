using NullByte.Core.Views;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void AttachGame_WhenCalled_CreatesChildViewModelsBoundToGameAndTerminal()
    {
        var game = new FakeGame();
        var terminal = new FakeTerminal();
        using var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());

        Assert.Null(viewModel.Status);
        Assert.Null(viewModel.Operations);
        Assert.Null(viewModel.Terminal);

        viewModel.AttachGame(game, terminal);

        Assert.NotNull(viewModel.Status);
        Assert.NotNull(viewModel.Operations);
        Assert.NotNull(viewModel.Terminal);
        Assert.Single(viewModel.Terminal!.Lines);

        game.Publish(FakeGame.CreateView(new PlayerView(5m, "home", "home", string.Empty, 1, 0d)));
        Assert.Contains("$5.00", viewModel.Status!.PlayerStatus);

        terminal.PublishNotification(new TerminalEntry("hello", TerminalEntryKind.Output));
        Assert.Contains(viewModel.Terminal.Lines, line => line.Text == "hello");
    }

    [Fact]
    public void AttachGame_WhenCalledTwice_ThrowsInvalidOperationException()
    {
        var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());
        viewModel.AttachGame(new FakeGame(), new FakeTerminal());

        Assert.Throws<InvalidOperationException>(() => viewModel.AttachGame(new FakeGame(), new FakeTerminal()));
    }

    [Fact]
    public void Dispose_WhenCalled_StopsApplyingUpdates()
    {
        var game = new FakeGame();
        var terminal = new FakeTerminal();
        var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());
        viewModel.AttachGame(game, terminal);
        var status = viewModel.Status!;
        var terminalViewModel = viewModel.Terminal!;
        var originalStatus = status.PlayerStatus;

        viewModel.Dispose();
        game.Publish(FakeGame.CreateView(new PlayerView(99m, "home", "home", string.Empty, 1, 0d)));
        terminal.PublishNotification(new TerminalEntry("after", TerminalEntryKind.Output));

        Assert.Equal(originalStatus, status.PlayerStatus);
        Assert.DoesNotContain(terminalViewModel.Lines, line => line.Text == "after");
    }
}
