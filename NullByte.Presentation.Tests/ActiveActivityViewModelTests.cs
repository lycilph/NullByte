using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;
using System.Globalization;
using System.Reactive.Subjects;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests;

public sealed class ActiveActivityViewModelTests
{
    [Fact]
    public async Task Apply_FocusedActiveActivity_ShowsDialogOnceAcrossRepeatedTicks()
    {
        var game = new FakeGame(CreateView("Focused", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);
        var dispatcher = Dispatcher.CurrentDispatcher;

        PumpDispatcher(dispatcher);
        viewModel.Apply(CreateView("Focused", "Active", elapsedSeconds: 61));
        viewModel.Apply(CreateView("Focused", "Active", elapsedSeconds: 62));
        PumpDispatcher(dispatcher);

        Assert.True(dialog.IsShown);
        Assert.True(viewModel.IsDialogShown);
        Assert.Equal(1, dialog.ShowCount);
    }

    [Theory]
    [InlineData("Focused", "Active", true)]
    [InlineData("Background", "Active", false)]
    [InlineData("Focused", "Stopped", false)]
    [InlineData("Focused", "Completed", false)]
    [InlineData("Background", "Stopped", false)]
    public async Task Apply_ModeAndLifecycle_ShowsDialogOnlyWhenActiveAndFocused(
        string mode, string lifecycle, bool expectedShown)
    {
        var game = new FakeGame(CreateView(mode, lifecycle));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);

        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.Equal(expectedShown, dialog.IsShown);
        Assert.Equal(expectedShown ? 1 : 0, dialog.ShowCount);
    }

    [Fact]
    public async Task Apply_FocusedToBackground_HidesDialog()
    {
        var game = new FakeGame(CreateView("Focused", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);
        var dispatcher = Dispatcher.CurrentDispatcher;
        PumpDispatcher(dispatcher);
        Assert.True(dialog.IsShown);

        game.Publish(CreateView("Background", "Active"));
        PumpDispatcher(dispatcher);

        Assert.False(dialog.IsShown);
        Assert.False(viewModel.IsDialogShown);
        Assert.Equal(1, dialog.HideCount);
    }

    [Theory]
    [InlineData("Focused", "Stopped")]
    [InlineData("Focused", "Completed")]
    public async Task Apply_FocusedToEndedLifecycle_HidesDialog(string mode, string lifecycle)
    {
        var game = new FakeGame(CreateView("Focused", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);
        var dispatcher = Dispatcher.CurrentDispatcher;
        PumpDispatcher(dispatcher);
        Assert.True(dialog.IsShown);

        game.Publish(CreateView(mode, lifecycle));
        PumpDispatcher(dispatcher);

        Assert.False(dialog.IsShown);
        Assert.False(viewModel.IsDialogShown);
    }

    [Fact]
    public async Task Apply_BackgroundToFocused_ShowsDialogAgain()
    {
        var game = new FakeGame(CreateView("Background", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);
        var dispatcher = Dispatcher.CurrentDispatcher;
        PumpDispatcher(dispatcher);
        Assert.False(dialog.IsShown);

        game.Publish(CreateView("Focused", "Active"));
        PumpDispatcher(dispatcher);
        Assert.True(dialog.IsShown);

        game.Publish(CreateView("Background", "Active"));
        PumpDispatcher(dispatcher);
        Assert.False(dialog.IsShown);

        game.Publish(CreateView("Focused", "Active"));
        PumpDispatcher(dispatcher);

        Assert.True(dialog.IsShown);
        Assert.Equal(2, dialog.ShowCount);
    }

    [Fact]
    public async Task Apply_NoActivity_DoesNotShowDialog()
    {
        var game = new FakeGame(CreateView(null, null));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);

        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.False(dialog.IsShown);
        Assert.Equal(0, dialog.ShowCount);
        Assert.False(viewModel.IsRunning);
        Assert.Equal("", viewModel.Heading);
    }

    [Fact]
    public async Task BackgroundCommand_ActiveFocusedActivity_SubmitsBackgroundModeCommand()
    {
        var game = new FakeGame(CreateView("Focused", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);

        await ((IAsyncRelayCommand)viewModel.BackgroundCommand).ExecuteAsync(null);

        var command = Assert.Single(game.SubmittedCommands);
        Assert.IsType<SetActivityModeCommand>(command);
        Assert.Equal(ActivityAttentionMode.Background, ((SetActivityModeCommand)command).Mode);
    }

    [Fact]
    public async Task StopCommand_ActiveFocusedActivity_SubmitsStopCommand()
    {
        var game = new FakeGame(CreateView("Focused", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);

        await ((IAsyncRelayCommand)viewModel.StopCommand).ExecuteAsync(null);

        Assert.IsType<StopActivityCommand>(Assert.Single(game.SubmittedCommands));
    }

    [Fact]
    public async Task BackgroundCommand_RejectedByGame_KeepsDialogOpenAndShowsStatus()
    {
        var game = new FakeGame(CreateView("Focused", "Active")) { RejectActivityCommands = true };
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);
        PumpDispatcher(Dispatcher.CurrentDispatcher);
        Assert.True(dialog.IsShown);

        await ((IAsyncRelayCommand)viewModel.BackgroundCommand).ExecuteAsync(null);
        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.True(dialog.IsShown);
        Assert.Equal(0, dialog.HideCount);
        Assert.Equal("No activity is active.", viewModel.Status);
    }

    [Fact]
    public async Task Dispose_FocusedActivity_HidesDialog()
    {
        var game = new FakeGame(CreateView("Focused", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        var viewModel = new ActiveActivityViewModel(session, dialog);
        PumpDispatcher(Dispatcher.CurrentDispatcher);
        Assert.True(dialog.IsShown);

        viewModel.Dispose();
        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.False(dialog.IsShown);
    }

    [Fact]
    public async Task Apply_ActiveActivity_ShowsMoneyAndOnlyTheAffectedSkillsInSkillOrder()
    {
        var levels = ImmutableDictionary<string, int>.Empty.Add("Hacking", 7).Add("Strength", 3);
        var game = new FakeGame(CreateView("Focused", "Active", money: 1234567, levels: levels))
        {
            AffectedSkills = ["Charisma", "Hacking"]
        };
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);

        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.Equal($"${1234567m.ToString("N0", CultureInfo.CurrentCulture)}", viewModel.MoneyDisplay);
        Assert.Equal(["Hacking", "Charisma"], viewModel.Skills.Select(skill => skill.Name));
        Assert.Equal(7, viewModel.Skills[0].Level);
        Assert.Equal(1, viewModel.Skills[1].Level);
        Assert.True(viewModel.HasSkills);
    }

    [Fact]
    public async Task Apply_ActivityWithoutKnownSkills_ShowsNoSkills()
    {
        var game = new FakeGame(CreateView("Focused", "Active"));
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);

        PumpDispatcher(Dispatcher.CurrentDispatcher);

        Assert.Empty(viewModel.Skills);
        Assert.False(viewModel.HasSkills);
    }

    [Fact]
    public async Task Apply_ActivityEnds_ClearsSkills()
    {
        var game = new FakeGame(CreateView("Focused", "Active")) { AffectedSkills = ["Hacking"] };
        var dialog = new FakeActiveActivityDialogService();
        await using var session = new GameSession(game);
        using var viewModel = new ActiveActivityViewModel(session, dialog);
        var dispatcher = Dispatcher.CurrentDispatcher;
        PumpDispatcher(dispatcher);
        Assert.True(viewModel.HasSkills);

        game.Publish(CreateView(null, null));
        PumpDispatcher(dispatcher);

        Assert.Empty(viewModel.Skills);
        Assert.False(viewModel.HasSkills);
    }

    [Fact]
    public void Heading_StudyActivity_FormatsLifecycleAndKind()
    {
        var activity = new ActivityProgressView(
            "Study", "algorithms", "Focused", TimeSpan.FromSeconds(65), 0, 0, 0, 0, 0, true);

        Assert.Equal("ACTIVE · STUDY", ActivityDisplayFormatter.Heading(activity));
    }

    [Fact]
    public void Details_CrimeActivity_IncludesProgressChanceAndEarnings()
    {
        var activity = new ActivityProgressView(
            "Crime", "mug", "Focused", TimeSpan.FromSeconds(2), 0.5, 10, 0, 4, 1, true,
            CrimeChance: 0.25);

        var details = ActivityDisplayFormatter.Details(activity);

        Assert.Contains("of this attempt", details);
        Assert.Contains("chance", details);
        Assert.Contains("1/4 succeeded", details);
        Assert.Contains("earned", details);
    }

    [Fact]
    public void Details_StudyActivity_IncludesElapsedMoneyAndExperience()
    {
        var activity = new ActivityProgressView(
            "Study", "algorithms", "Background", TimeSpan.FromSeconds(65), 0, 12.5, 3.25, 0, 0, true);

        var details = ActivityDisplayFormatter.Details(activity);

        Assert.Contains("00:01:05 elapsed", details);
        Assert.Contains("net", details);
        Assert.Contains("XP", details);
    }

    private static GameDynamicView CreateView(
        string? mode,
        string? lifecycle,
        double elapsedSeconds = 65,
        decimal money = 0,
        ImmutableDictionary<string, int>? levels = null) => new(
        money, 0, ImmutableDictionary<string, double>.Empty, levels ?? ImmutableDictionary<string, int>.Empty, [],
        activity: mode is null ? null : new ActivityProgressView(
            "Study", "algorithms", mode, TimeSpan.FromSeconds(elapsedSeconds), 0, 12.5, 3.25, 0, 0, true,
            lifecycle ?? "Active"));

    private static void PumpDispatcher(Dispatcher dispatcher)
    {
        var frame = new DispatcherFrame();
        dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeActiveActivityDialogService : IActiveActivityDialogService
    {
        private TaskCompletionSource<object?>? completion;

        public int ShowCount { get; private set; }
        public int HideCount { get; private set; }
        public bool IsShown { get; private set; }

        public Task ShowAsync(ActiveActivityViewModel viewModel)
        {
            ShowCount++;
            IsShown = true;
            completion ??= new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
            return completion.Task;
        }

        public Task HideAsync()
        {
            HideCount++;
            IsShown = false;
            completion?.TrySetResult(null);
            completion = null;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeGame(GameDynamicView current) : IGame, IGameQueries
    {
        private readonly Subject<GameDynamicView> views = new();

        public List<object> SubmittedCommands { get; } = [];
        public bool RejectActivityCommands { get; init; }
        public ImmutableArray<string> AffectedSkills { get; init; } = [];
        public GameDynamicView Current { get; private set; } = current;
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => System.Reactive.Linq.Observable.Empty<GameEvent>();
        public GameClock Clock { get; } = new();

        public void Publish(GameDynamicView view)
        {
            Current = view;
            views.OnNext(view);
        }

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default)
        {
            SubmittedCommands.Add(command);
            if (RejectActivityCommands && command is StopActivityCommand or SetActivityModeCommand)
            {
                return Task.FromResult((CommandResult<TResult>)(object)CommandResult<string>.Rejected(
                    "no-active-activity", "No activity is active."));
            }

            return Task.FromResult(CommandResult<TResult>.Success(default!));
        }

        public Task<TResult> QueryAsync<TResult>(IGameQuery<TResult> query, CancellationToken cancellationToken = default)
        {
            if (query is GetActivityStateQuery)
            {
                var view = new ActivityStateView(
                    "Study", "algorithms", "Focused", TimeSpan.Zero, 0, 0, 0, 0, 0, true,
                    null, null, 0, "Algorithms", AffectedSkills: AffectedSkills);
                return Task.FromResult((TResult)(object)view);
            }

            if (query is GetSkillProgressQuery)
                return Task.FromResult((TResult)(object)new SkillProgressView([]));

            throw new NotSupportedException(query.GetType().Name);
        }

        public ValueTask DisposeAsync()
        {
            views.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
