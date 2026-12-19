using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Core.Persistence.Contracts;
using NullByte.Core.Persistence.Model;
using NullByte.Core.Terminal;
using System.IO;
using System.Reactive.Subjects;
using System.Windows.Threading;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;

namespace NullByte.Presentation.Tests;

public sealed class StatsViewModelTests
{
    [Fact]
    public async Task Construct_GameSnapshot_ProjectsAllSixSkillLevels()
    {
        var network = new Network();
        var home = new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(home);
        var player = new Player(0, home.Id);
        player.Skills.AddExperience(SkillKind.Hacking, 10_000);
        player.Skills.AddExperience(SkillKind.Strength, 2_000);
        var balance = new BalanceConfig
        {
            HackingSkillMultiplier = 2,
            StrengthSkillMultiplier = 0.5
        };
        var formulas = new SkillFormulas(balance);
        await using var game = new Game(
            new GameState(player, network, DateTimeOffset.UtcNow),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            skillFormulas: formulas, activityCatalog: ActivityCatalog.Empty);
        using var viewModel = new StatsViewModel(game, new TerminalSession(new StubDispatcher()), new RecordingSaveCoordinator());

        Assert.Equal(6, viewModel.Skills.Count);
        Assert.Equal(formulas.CalculateLevel(SkillKind.Hacking, 10_000), viewModel.Skills.Single(skill => skill.Name == "Hacking").Level);
        Assert.Equal(formulas.CalculateLevel(SkillKind.Strength, 2_000), viewModel.Skills.Single(skill => skill.Name == "Strength").Level);
        Assert.Equal(
            ["Hacking", "Strength", "Defense", "Dexterity", "Agility", "Charisma"],
            viewModel.Skills.Select(skill => skill.Name));
    }

    [Fact]
    public async Task Refresh_BackgroundActiveActivity_ShowsHeadingAndDetailsTooltip()
    {
        var activity = new ActivityProgressView(
            "Study", "algorithms", "Background", TimeSpan.FromSeconds(65), 0, 12.5, 3.25, 0, 0, true);
        var game = new FakeGame(CreateView(activity));
        await using var session = new GameSession(game);
        using var viewModel = new StatsViewModel(session, new TerminalSession(new StubDispatcher()), new RecordingSaveCoordinator());

        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.True(viewModel.IsBackgroundActivityVisible);
        Assert.Equal("Algorithms", viewModel.BackgroundActivityName);
        Assert.Equal(ActivityDisplayFormatter.Details(activity), viewModel.BackgroundActivityTooltip);
    }

    [Theory]
    [InlineData("Background", "Active", true)]
    [InlineData("Focused", "Active", false)]
    [InlineData("Background", "Stopped", false)]
    [InlineData("Background", "Completed", false)]
    public async Task Refresh_ModeAndLifecycle_ShowsIndicatorOnlyWhenActiveAndBackground(
        string mode, string lifecycle, bool expectedVisible)
    {
        var activity = new ActivityProgressView(
            "Study", "algorithms", mode, TimeSpan.FromSeconds(65), 0, 0, 0, 0, 0, true, lifecycle);
        var game = new FakeGame(CreateView(activity));
        await using var session = new GameSession(game);
        using var viewModel = new StatsViewModel(session, new TerminalSession(new StubDispatcher()), new RecordingSaveCoordinator());

        Assert.Equal(expectedVisible, viewModel.IsBackgroundActivityVisible);
    }

    [Fact]
    public async Task Refresh_NoActivity_HidesIndicator()
    {
        var game = new FakeGame(CreateView(null));
        await using var session = new GameSession(game);
        using var viewModel = new StatsViewModel(session, new TerminalSession(new StubDispatcher()), new RecordingSaveCoordinator());

        Assert.False(viewModel.IsBackgroundActivityVisible);
    }

    [Fact]
    public async Task FocusActivityCommand_BackgroundActivity_SubmitsFocusedModeCommand()
    {
        var activity = new ActivityProgressView(
            "Study", "algorithms", "Background", TimeSpan.FromSeconds(65), 0, 0, 0, 0, 0, true);
        var game = new FakeGame(CreateView(activity));
        await using var session = new GameSession(game);
        using var viewModel = new StatsViewModel(session, new TerminalSession(new StubDispatcher()), new RecordingSaveCoordinator());

        await ((IAsyncRelayCommand)viewModel.FocusActivityCommand).ExecuteAsync(null);

        var command = Assert.Single(game.SubmittedCommands);
        Assert.IsType<SetActivityModeCommand>(command);
        Assert.Equal(ActivityAttentionMode.Focused, ((SetActivityModeCommand)command).Mode);
    }

    [Fact]
    public async Task QuickSaveCommand_Executed_SavesToQuickSaveSlot()
    {
        var coordinator = new RecordingSaveCoordinator();
        var game = new FakeGame(CreateView(null));
        using var viewModel = new StatsViewModel(game, new TerminalSession(new StubDispatcher()), coordinator);

        await ((IAsyncRelayCommand)viewModel.QuickSaveCommand).ExecuteAsync(null);

        Assert.Equal(["quick-save"], coordinator.SavedSlots);
        Assert.Equal("Quick saved.", viewModel.QuickSaveStatus);
        Assert.True(viewModel.QuickSaveCommand.CanExecute(null));
    }

    [Fact]
    public async Task QuickSaveCommand_SaveFails_ReportsFailureAndAllowsRetry()
    {
        var coordinator = new RecordingSaveCoordinator
        {
            OnSave = _ => Task.FromException(new IOException("disk full"))
        };
        var game = new FakeGame(CreateView(null));
        using var viewModel = new StatsViewModel(game, new TerminalSession(new StubDispatcher()), coordinator);

        await ((IAsyncRelayCommand)viewModel.QuickSaveCommand).ExecuteAsync(null);

        Assert.Contains("disk full", viewModel.QuickSaveStatus);
        Assert.True(viewModel.QuickSaveCommand.CanExecute(null));

        coordinator.OnSave = null;
        await ((IAsyncRelayCommand)viewModel.QuickSaveCommand).ExecuteAsync(null);

        Assert.Equal("Quick saved.", viewModel.QuickSaveStatus);
        Assert.Equal(["quick-save", "quick-save"], coordinator.SavedSlots);
    }

    [Fact]
    public async Task QuickSaveCommand_SaveInProgress_DisablesCommand()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var coordinator = new RecordingSaveCoordinator { OnSave = _ => gate.Task };
        var game = new FakeGame(CreateView(null));
        using var viewModel = new StatsViewModel(game, new TerminalSession(new StubDispatcher()), coordinator);

        var execution = ((IAsyncRelayCommand)viewModel.QuickSaveCommand).ExecuteAsync(null);

        Assert.True(viewModel.IsQuickSaving);
        Assert.False(viewModel.QuickSaveCommand.CanExecute(null));

        gate.SetResult();
        await execution;

        Assert.False(viewModel.IsQuickSaving);
        Assert.True(viewModel.QuickSaveCommand.CanExecute(null));
    }

    private static GameDynamicView CreateView(ActivityProgressView? activity) => new(
        0, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, [],
        activity: activity);

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeGame(GameDynamicView current) : IGame, IGameQueries
    {
        private readonly Subject<GameDynamicView> views = new();

        public List<object> SubmittedCommands { get; } = [];
        public GameDynamicView Current { get; } = current;
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => System.Reactive.Linq.Observable.Empty<GameEvent>();
        public GameClock Clock { get; } = new();

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default)
        {
            SubmittedCommands.Add(command);
            return Task.FromResult(CommandResult<TResult>.Success(default!));
        }

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default)
        {
            if (query is GetActivityStateQuery)
            {
                var view = new ActivityStateView(
                    "Study", "algorithms", "Background", TimeSpan.Zero, 0, 0, 0, 0, 0, true,
                    null, null, 0, "Algorithms");
                return Task.FromResult((TResult)(object)view);
            }

            if (query is GetSkillProgressQuery)
            {
                var view = new SkillProgressView([]);
                return Task.FromResult((TResult)(object)view);
            }

            throw new NotSupportedException(query.GetType().Name);
        }

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingSaveCoordinator : IGameSaveCoordinator
    {
        public List<string> SavedSlots { get; } = [];

        public Func<string, Task>? OnSave { get; set; }

        public Task SaveAsync(string slotName, CancellationToken cancellationToken = default)
        {
            SavedSlots.Add(slotName);
            return OnSave?.Invoke(slotName) ?? Task.CompletedTask;
        }

        public Task AutosaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task StartNewGameAsync(NewGameMode mode, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task PrestigeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task LoadAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GameSaveSlotInfo>>([]);

        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class StubDispatcher : IRoutineDispatcher
    {
        public TerminalOperationProgress? ActiveOperation => null;

        public event Action<TerminalOperationProgress?>? OperationProgressChanged
        {
            add { }
            remove { }
        }

        public event Action<TerminalOutputEntry>? OutputProduced
        {
            add { }
            remove { }
        }

        public Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default) => Task.FromResult(new CompletionResult(0, 0, []));

        public TerminalResult Dispatch(string command) => TerminalResult.Continue();
    }
}
