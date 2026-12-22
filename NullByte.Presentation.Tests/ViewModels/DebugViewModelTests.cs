using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class DebugViewModelTests
{
    [Fact]
    public void Constructor_DefaultState_PanelIsHiddenAndShowsCurrentBalance()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(new PlayerView(1234.5m, "home", "home", string.Empty, 1, 0d)));

        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());

        Assert.False(viewModel.IsPanelVisible);
        Assert.Equal("$1,234.50", viewModel.PlayerMoneyDisplay);
        Assert.Equal("100000", viewModel.MoneyToAdd);
        Assert.True(viewModel.AddMoneyCommand.CanExecute(null));
    }

    [Fact]
    public void TogglePanel_ChangesVisibility()
    {
        using var viewModel = new DebugViewModel(new FakeGame(), new ImmediateDispatcher());

        viewModel.TogglePanelCommand.Execute(null);
        Assert.True(viewModel.IsPanelVisible);

        viewModel.TogglePanelCommand.Execute(null);
        Assert.False(viewModel.IsPanelVisible);
    }

    [Fact]
    public void Views_UpdatePlayerMoneyAndHackingDisplays()
    {
        var game = new FakeGame();
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());

        game.Publish(FakeGame.CreateView(new PlayerView(42.25m, "home", "home", string.Empty, 7, 123.5d)));

        Assert.Equal("$42.25", viewModel.PlayerMoneyDisplay);
        Assert.Equal("Level 7 · 123.5 XP", viewModel.PlayerHackingDisplay);
    }

    [Fact]
    public async Task AddMoney_ValidAmount_SubmitsUiEarnMoneyCommandWithDebugReasonAndReportsBalance()
    {
        var game = new FakeGame();
        game.SendHandler = (command, _) =>
        {
            var amount = Assert.IsType<EarnMoneyCommand>(command).Amount;
            return Task.FromResult<object?>(CommandResult<decimal>.Success(amount + 1_000m));
        };
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());
        viewModel.MoneyToAdd = "250000";

        await viewModel.AddMoneyCommand.ExecuteAsync(null);

        var (command, actor) = Assert.Single(game.SentCommands);
        var earnMoney = Assert.IsType<EarnMoneyCommand>(command);
        Assert.Equal(250_000m, earnMoney.Amount);
        Assert.Equal("debug", earnMoney.Reason);
        Assert.Equal(Actor.Ui, actor);
        Assert.Equal("$251,000.00", viewModel.PlayerMoneyDisplay);
        Assert.Equal("Added $250,000.00. Balance: $251,000.00.", viewModel.MoneyStatus);
        Assert.False(viewModel.IsAddingMoney);
        Assert.True(viewModel.AddMoneyCommand.CanExecute(null));
    }

    [Fact]
    public async Task AddMoney_WhileInFlight_DisablesCommand()
    {
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var game = new FakeGame { SendHandler = (_, _) => pending.Task };
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());

        var add = viewModel.AddMoneyCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsAddingMoney);
        Assert.False(viewModel.AddMoneyCommand.CanExecute(null));
        pending.SetResult(CommandResult<decimal>.Success(100_000m));
        await add;
        Assert.False(viewModel.IsAddingMoney);
        Assert.True(viewModel.AddMoneyCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("-100")]
    [InlineData("0")]
    public async Task AddMoney_InvalidAmount_IsDisabledAndSubmitsNothing(string amount)
    {
        var game = new FakeGame();
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());
        viewModel.MoneyToAdd = amount;

        Assert.False(viewModel.AddMoneyCommand.CanExecute(null));
        await viewModel.AddMoneyCommand.ExecuteAsync(null);
        Assert.Empty(game.SentCommands);
    }

    [Fact]
    public async Task AddMoney_Rejected_ReportsMessageAndKeepsBalanceAndAllowsRetry()
    {
        var game = new FakeGame
        {
            SendHandler = (_, _) => Task.FromResult<object?>(
                CommandResult<decimal>.Rejected("money-overflow", "The amount would exceed the maximum supported balance."))
        };
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());
        game.Publish(FakeGame.CreateView(new PlayerView(15m, "home", "home", string.Empty, 1, 0d)));
        viewModel.MoneyToAdd = "5";

        await viewModel.AddMoneyCommand.ExecuteAsync(null);

        Assert.Equal("The amount would exceed the maximum supported balance.", viewModel.MoneyStatus);
        Assert.Equal("$15.00", viewModel.PlayerMoneyDisplay);
        Assert.True(viewModel.AddMoneyCommand.CanExecute(null));
    }

    [Fact]
    public async Task SetHackingLevel_ValidLevel_SubmitsUiCommandAndReportsResult()
    {
        var game = new FakeGame();
        game.SendHandler = (command, _) =>
        {
            var level = Assert.IsType<SetHackingLevelCommand>(command).Level;
            return Task.FromResult<object?>(
                CommandResult<SetHackingLevelResult>.Success(new SetHackingLevelResult(level, 987.5d)));
        };
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());
        viewModel.HackingLevelToSet = "42";

        await viewModel.SetHackingLevelCommand.ExecuteAsync(null);

        var (command, actor) = Assert.Single(game.SentCommands);
        var setLevel = Assert.IsType<SetHackingLevelCommand>(command);
        Assert.Equal(42, setLevel.Level);
        Assert.Equal(Actor.Ui, actor);
        Assert.Equal("Level 42 · 987.5 XP", viewModel.PlayerHackingDisplay);
        Assert.Equal("Hacking level set to 42.", viewModel.HackingLevelStatus);
        Assert.False(viewModel.IsSettingHackingLevel);
        Assert.True(viewModel.SetHackingLevelCommand.CanExecute(null));
    }

    [Fact]
    public async Task SetHackingLevel_WhileInFlight_DisablesCommand()
    {
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var game = new FakeGame { SendHandler = (_, _) => pending.Task };
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());

        var setLevel = viewModel.SetHackingLevelCommand.ExecuteAsync(null);

        Assert.True(viewModel.IsSettingHackingLevel);
        Assert.False(viewModel.SetHackingLevelCommand.CanExecute(null));
        pending.SetResult(CommandResult<SetHackingLevelResult>.Success(new SetHackingLevelResult(100, 1d)));
        await setLevel;
        Assert.False(viewModel.IsSettingHackingLevel);
        Assert.True(viewModel.SetHackingLevelCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("99999999999999999999")]
    public async Task SetHackingLevel_InvalidLevel_IsDisabledAndSubmitsNothing(string level)
    {
        var game = new FakeGame();
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());
        viewModel.HackingLevelToSet = level;

        Assert.False(viewModel.SetHackingLevelCommand.CanExecute(null));
        await viewModel.SetHackingLevelCommand.ExecuteAsync(null);
        Assert.Empty(game.SentCommands);
    }

    [Fact]
    public async Task SetHackingLevel_Rejected_ReportsMessageAndAllowsRetry()
    {
        var game = new FakeGame
        {
            SendHandler = (_, _) => Task.FromResult<object?>(
                CommandResult<SetHackingLevelResult>.Rejected("hacking-level-too-high", "That hacking level is too high."))
        };
        using var viewModel = new DebugViewModel(game, new ImmediateDispatcher());
        viewModel.HackingLevelToSet = "999999";

        await viewModel.SetHackingLevelCommand.ExecuteAsync(null);

        Assert.Equal("That hacking level is too high.", viewModel.HackingLevelStatus);
        Assert.True(viewModel.SetHackingLevelCommand.CanExecute(null));
    }

    [Fact]
    public async Task AddMoney_WhenDisposedWhileInFlight_DropsQueuedResult()
    {
        var pending = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var game = new FakeGame { SendHandler = (_, _) => pending.Task };
        var dispatcher = new QueuedDispatcher();
        var viewModel = new DebugViewModel(game, dispatcher);
        var originalMoney = viewModel.PlayerMoneyDisplay;

        var add = viewModel.AddMoneyCommand.ExecuteAsync(null);
        pending.SetResult(CommandResult<decimal>.Success(250m));
        await add;
        viewModel.Dispose();
        dispatcher.RunAll();

        Assert.Equal(originalMoney, viewModel.PlayerMoneyDisplay);
        Assert.Equal(string.Empty, viewModel.MoneyStatus);
    }

    [Fact]
    public void Dispose_StopsApplyingViewUpdates()
    {
        var game = new FakeGame();
        var viewModel = new DebugViewModel(game, new ImmediateDispatcher());
        var originalMoney = viewModel.PlayerMoneyDisplay;
        var originalHacking = viewModel.PlayerHackingDisplay;
        viewModel.Dispose();

        game.Publish(FakeGame.CreateView(new PlayerView(99m, "home", "home", string.Empty, 9, 500d)));

        Assert.Equal(originalMoney, viewModel.PlayerMoneyDisplay);
        Assert.Equal(originalHacking, viewModel.PlayerHackingDisplay);
    }
}
