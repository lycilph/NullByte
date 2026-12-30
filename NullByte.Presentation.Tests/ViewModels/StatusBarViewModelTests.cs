using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Interfaces.Classic.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class StatusBarViewModelTests
{
    [Fact]
    public void Constructor_WhenInitialized_FormatsPlayerAndClockStatus()
    {
        var game = new FakeGame
        {
            Clock = new GameClock(TimeSpan.FromSeconds(65), 2.5d, false)
        };
        game.Publish(FakeGame.CreateView(new PlayerView(1234.5m, "n00dles", "home", "scripts", 3, 12.34d)));

        using var viewModel = new StatusBarViewModel(game, new ImmediateDispatcher());

        Assert.Equal("$1,234.50 | n00dles:/scripts | Hacking 3 (12.3 XP)", viewModel.PlayerStatus);
        Assert.Equal("2.5x | 01:05", viewModel.ClockStatus);
    }

    [Fact]
    public void Dispose_WithQueuedViewUpdate_DropsThePendingUpdate()
    {
        var game = new FakeGame();
        var dispatcher = new QueuedDispatcher();
        using var viewModel = new StatusBarViewModel(game, dispatcher);
        var status = viewModel.PlayerStatus;
        var clock = viewModel.ClockStatus;
        game.Publish(
            FakeGame.CreateView(new PlayerView(99m, "n00dles", "home", string.Empty, 5, 10d)),
            new GameClock(TimeSpan.FromMinutes(5), 2d, false));

        viewModel.Dispose();
        dispatcher.RunAll();

        Assert.Equal(status, viewModel.PlayerStatus);
        Assert.Equal(clock, viewModel.ClockStatus);
    }

    [Fact]
    public void Publish_WhenPausedWithHourElapsed_FormatsPausedClock()
    {
        var game = new FakeGame();
        using var viewModel = new StatusBarViewModel(game, new ImmediateDispatcher());

        game.Publish(
            FakeGame.CreateView(new PlayerView(0m, "home", "home", string.Empty, 1, 0d)),
            new GameClock(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(2), 1d, true));

        Assert.Equal("$0.00 | home:/ | Hacking 1 (0.0 XP)", viewModel.PlayerStatus);
        Assert.Equal("Paused | 01:00:02", viewModel.ClockStatus);
    }
}
