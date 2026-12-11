using System.Reactive.Linq;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using NullByte.Presentation.Navigation;
using NullByte.Scripting;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class DebugViewModelTests
{
    [Fact]
    public void Constructor_DefaultsPanelVisibility_ForBuildConfiguration()
    {
        using var viewModel = CreateViewModel(new BlockingScriptHost(), out _, out _);
#if DEBUG
        Assert.True(viewModel.IsPanelVisible);
#else
        Assert.False(viewModel.IsPanelVisible);
#endif
    }

    [Fact]
    public void TogglePanel_ChangesVisibility()
    {
        using var viewModel = CreateViewModel(new BlockingScriptHost(), out _, out _);
        var initialVisibility = viewModel.IsPanelVisible;
        viewModel.TogglePanelCommand.Execute(null);
        Assert.Equal(!initialVisibility, viewModel.IsPanelVisible);
    }

    [Fact]
    public async Task StopScript_RunningScript_CancelsExecutionAndRestoresCommands()
    {
        var scriptHost = new BlockingScriptHost();
        using var viewModel = CreateViewModel(scriptHost, out var terminalSession, out _);
        var runTask = viewModel.RunShowcaseScriptCommand.ExecuteAsync(null);
        await scriptHost.Started.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(viewModel.IsScriptRunning);
        Assert.False(viewModel.RunShowcaseScriptCommand.CanExecute(null));
        Assert.True(viewModel.StopScriptCommand.CanExecute(null));

        viewModel.StopScriptCommand.Execute(null);
        await runTask;

        Assert.True(scriptHost.CancellationRequested);
        Assert.False(viewModel.IsScriptRunning);
        Assert.True(viewModel.RunShowcaseScriptCommand.CanExecute(null));
        Assert.False(viewModel.StopScriptCommand.CanExecute(null));
        Assert.Equal("Script stopped.", terminalSession.Output[^1].Text);
        Assert.Equal(TerminalOutputKind.Script, terminalSession.Output[^1].Kind);
    }

    [Fact]
    public async Task RunShowcaseScript_ScriptOutput_AppendsToTheTerminalTranscriptAsScriptOutput()
    {
        using var viewModel = CreateViewModel(new PrintingScriptHost("script message"), out var terminalSession, out _);

        await viewModel.RunShowcaseScriptCommand.ExecuteAsync(null);

        var entry = Assert.Single(terminalSession.Output, output => output.Text == "script message");
        Assert.Equal(TerminalOutputKind.Script, entry.Kind);
    }

    [Fact]
    public void ReplayStartup_NavigatesToStartupViewModel()
    {
        var navigation = new FakeNavigationService();
        using var viewModel = new DebugViewModel(
            new FakeGame(),
            new BlockingScriptHost(),
            new TerminalSession(new TestDispatcher()),
            navigation);

        viewModel.ReplayStartupCommand.Execute(null);

        Assert.Equal(typeof(StartupViewModel), navigation.CurrentViewModel);
    }

    [Fact]
    public async Task AddMoney_ValidAmount_SubmitsAddPlayerMoneyCommandAndReportsNewBalance()
    {
        using var viewModel = CreateViewModel(new BlockingScriptHost(), out _, out var game);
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
        using var viewModel = CreateViewModel(new BlockingScriptHost(), out _, out var game);
        viewModel.MoneyToAdd = amount;

        Assert.False(viewModel.AddMoneyCommand.CanExecute(null));
        Assert.Empty(game.SubmittedCommands);
    }

    private static DebugViewModel CreateViewModel(IScriptHost scriptHost, out ITerminalSession terminalSession, out FakeGame game)
    {
        terminalSession = new TerminalSession(new TestDispatcher());
        game = new FakeGame();
        return new DebugViewModel(game, scriptHost, terminalSession, new FakeNavigationService());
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
    }

    private sealed class PrintingScriptHost(string message) : IScriptHost
    {
        public Task RunAsync(string source, Action<string> output, CancellationToken cancellationToken = default)
        {
            output(message);
            return Task.CompletedTask;
        }
    }

    private sealed class BlockingScriptHost : IScriptHost
    {
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool CancellationRequested { get; private set; }

        public async Task RunAsync(string source, Action<string> output, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult(true);
            try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); }
            catch (OperationCanceledException) { CancellationRequested = true; throw; }
        }
    }

    private sealed class TestDispatcher : ICommandDispatcher
    {
        public TerminalOperationProgress? ActiveOperation => null;
        public event Action<TerminalOperationProgress?>? OperationProgressChanged { add { } remove { } }
        public event Action<TerminalOutputEntry>? OutputProduced { add { } remove { } }
        public Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default) => Task.FromResult(new CompletionResult(0, 0, []));
        public TerminalResult Dispatch(string command) => TerminalResult.Continue();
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
