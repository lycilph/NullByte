using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Presentation.Navigation;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;
using System.Collections.Immutable;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests;

public sealed class DebugViewModelTests
{
    [Fact]
    public void Constructor_DefaultPanelState_PanelIsHidden()
    {
        using var viewModel = CreateViewModel(out _);

        Assert.False(viewModel.IsPanelVisible);
    }

    [Fact]
    public void TogglePanel_ChangesVisibility()
    {
        using var viewModel = CreateViewModel(out _);
        var initialVisibility = viewModel.IsPanelVisible;
        viewModel.TogglePanelCommand.Execute(null);
        Assert.Equal(!initialVisibility, viewModel.IsPanelVisible);
    }

    [Fact]
    public void ReplayStartup_NavigatesToStartupViewModel()
    {
        var navigation = new FakeNavigationService();
        using var viewModel = new DebugViewModel(new FakeGame(), navigation);

        viewModel.ReplayStartupCommand.Execute(null);

        Assert.Equal(typeof(StartupViewModel), navigation.CurrentViewModel);
    }

    [Fact]
    public async Task AddMoney_ValidAmount_SubmitsAddPlayerMoneyCommandAndReportsNewBalance()
    {
        using var viewModel = CreateViewModel(out var game);
        viewModel.MoneyToAdd = "250000";

        Assert.True(viewModel.AddMoneyCommand.CanExecute(null));
        await viewModel.AddMoneyCommand.ExecuteAsync(null);

        var command = Assert.Single(game.SubmittedCommands);
        Assert.IsType<AddPlayerMoneyCommand>(command);
        Assert.Equal(250_000m, ((AddPlayerMoneyCommand)command).Amount);
        Assert.Contains("Added $", viewModel.MoneyStatus);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("-100")]
    [InlineData("0")]
    public void AddMoney_InvalidAmount_IsDisabled(string amount)
    {
        using var viewModel = CreateViewModel(out var game);
        viewModel.MoneyToAdd = amount;

        Assert.False(viewModel.AddMoneyCommand.CanExecute(null));
        Assert.Empty(game.SubmittedCommands);
    }

    private static DebugViewModel CreateViewModel(out FakeGame game)
    {
        game = new FakeGame();
        return new DebugViewModel(game, new FakeNavigationService());
    }

    private sealed class FakeNavigationService : INavigationService
    {
        public object? CurrentViewModel { get; private set; }

        public event EventHandler? CurrentViewModelChanged;

        public void NavigateTo<TViewModel>() where TViewModel : class
        {
            CurrentViewModel = typeof(TViewModel);
            CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
        }

        public void NavigateTo(object viewModel)
        {
            CurrentViewModel = viewModel;
            CurrentViewModelChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class FakeGame : IGame
    {
        public GameDynamicView Current { get; } = new(0, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);
        public IObservable<GameDynamicView> Views => Observable.Empty<GameDynamicView>();
        public IObservable<GameEvent> Events => Observable.Empty<GameEvent>();
        public GameClock Clock { get; } = new();
        public List<object> SubmittedCommands { get; } = [];

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default)
        {
            if (command is AddPlayerMoneyCommand addMoney)
            {
                SubmittedCommands.Add(addMoney);
                var result = CommandResult<AddPlayerMoneyResult>.Success(new AddPlayerMoneyResult(addMoney.Amount, addMoney.Amount));
                return Task.FromResult((CommandResult<TResult>)(object)result);
            }

            throw new NotSupportedException();
        }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
