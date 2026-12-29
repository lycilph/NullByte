using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Views;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;
using NullByte.Presentation.Startup;
using NullByte.Presentation.ViewModels;
using NullByte.Presentation.Application.Interface;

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

        viewModel.AttachGame(game, terminal, new TerminalCommandCatalog([]));

        Assert.NotNull(viewModel.Status);
        Assert.NotNull(viewModel.Operations);
        Assert.NotNull(viewModel.Activity);
        Assert.NotNull(viewModel.Terminal);
        Assert.Single(viewModel.Terminal!.Lines);

        game.Publish(FakeGame.CreateView(new PlayerView(5m, "home", "home", string.Empty, 1, 0d)));
        Assert.Contains("$5.00", viewModel.Status!.PlayerStatus);

        terminal.PublishNotification(new TerminalEntry("hello", TerminalEntryKind.Output));
        Assert.Contains(viewModel.Terminal.Lines, line => line.Text == "hello");
    }

    [Fact]
    public void AttachGame_ActivityView_TogglesTerminalBlocking()
    {
        var game = new FakeGame();
        using var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());
        viewModel.AttachGame(game, new FakeTerminal(), new TerminalCommandCatalog([]));
        Assert.False(viewModel.Terminal!.IsBlocked);
        Assert.True(viewModel.Terminal.IsInputEnabled);

        var activity = TestActivity.View(
            new ActivityTarget.Study("computer-science", "rothman-university"),
            new ActivityLabelView("Computer Science", "Rothman University"),
            ActivityMode.Focused,
            TimeSpan.Zero);
        game.Publish(FakeGame.CreateView(activity: activity));

        Assert.True(viewModel.Activity!.IsBlocking);
        Assert.True(viewModel.Terminal.IsBlocked);
        Assert.False(viewModel.Terminal.IsInputEnabled);

        game.Publish(FakeGame.CreateView(activity: activity with { Mode = ActivityMode.Background }));

        Assert.False(viewModel.Activity.IsBlocking);
        Assert.False(viewModel.Terminal.IsBlocked);
        Assert.True(viewModel.Terminal.IsInputEnabled);
    }

    [Fact]
    public void AttachGame_ActivityAlreadyCurrent_BlocksTerminalImmediately()
    {
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(activity: TestActivity.View(
            new ActivityTarget.Study("computer-science", "rothman-university"),
            new ActivityLabelView("Computer Science", "Rothman University"),
            ActivityMode.Focused,
            TimeSpan.Zero)));
        using var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());

        viewModel.AttachGame(game, new FakeTerminal(), new TerminalCommandCatalog([]));

        Assert.True(viewModel.Activity!.IsBlocking);
        Assert.True(viewModel.Terminal!.IsBlocked);
        Assert.False(viewModel.Terminal.IsInputEnabled);
    }

    [Fact]
    public void AttachGame_WithSettingsAndStartupNotice_WiresSettingsAndAddsSystemLine()
    {
        using var directory = new TemporaryDirectory();
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        settings.Save(new PresentationSettings
        {
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        var game = new FakeGame();
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        using var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());

        viewModel.AttachGame(
            game,
            new FakeTerminal(),
            new TerminalCommandCatalog([]),
            interfaceSelection: selection,
            settings: settings,
            startupNotice: "Autosave could not be loaded.");

        Assert.Contains(
            viewModel.Terminal!.Lines,
            line => line.Kind == TerminalEntryKind.System && line.Text == "Autosave could not be loaded.");
        Assert.NotNull(viewModel.Enhanced);
        Assert.False(viewModel.Enhanced!.Settings.AutosaveEnabled);
        Assert.False(viewModel.Enhanced.Settings.SaveOnCloseAndLoadOnStart);
    }

    [Fact]
    public void AttachGame_WhenCalledTwice_ThrowsInvalidOperationException()
    {
        var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());
        viewModel.AttachGame(new FakeGame(), new FakeTerminal(), new TerminalCommandCatalog([]));

        Assert.Throws<InvalidOperationException>(() => viewModel.AttachGame(new FakeGame(), new FakeTerminal(), new TerminalCommandCatalog([])));
    }

    [Fact]
    public async Task AttachGame_WithCatalogueAndSaveService_WiresCompletionForSaveSlots()
    {
        using var directory = new TemporaryDirectory();
        var cancellationToken = TestContext.Current.CancellationToken;
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-1.json"), "{}", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "slot-2.json"), "{}", cancellationToken);
        var saves = new SaveGameService(
            directory.Path,
            snapshot => throw new InvalidOperationException("Slot listing must not load saves."));
        using var host = TerminalTestHost.Create(connectUnlocked: true, useSession: true, saves: saves);
        using var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());
        viewModel.AttachGame(host.Game, host.Terminal, host.Catalog, saves);
        viewModel.Terminal!.Input = "save ";

        var handled = await viewModel.Terminal.CompleteAsync();

        Assert.True(handled);
        Assert.True(viewModel.Terminal.IsCompletionOpen);
        Assert.Equal(["slot-1", "slot-2"], viewModel.Terminal.CompletionCandidates);
    }

    [Fact]
    public async Task AttachGame_WithInterfaceSelection_SwitchesShellWhilePreservingSharedTerminalState()
    {
        using var directory = new TemporaryDirectory();
        var game = new FakeGame();
        game.Publish(FakeGame.CreateView(hardware: TestSetup.UnlockedHardware));
        var terminal = new FakeTerminal
        {
            ExecuteHandler = (_, _) => Task.FromResult<IReadOnlyList<TerminalEntry>>(
                [new TerminalEntry("command output", TerminalEntryKind.Output)])
        };
        var settings = new SettingsService(Path.Combine(directory.Path, "settings.json"));
        using var selection = new InterfaceSelectionService(
            game,
            settings,
            new ImmediateDispatcher());
        var startup = new StartupViewModel(startWithAnimation: false);
        startup.Skip();
        startup.Dismiss();
        using var viewModel = new MainWindowViewModel(startup, new ImmediateDispatcher());

        viewModel.AttachGame(game, terminal, new TerminalCommandCatalog([]), interfaceSelection: selection);

        Assert.Equal(InterfaceKind.Classic, viewModel.ActiveInterface);
        Assert.True(viewModel.IsClassicShell);
        Assert.False(viewModel.IsEnhancedShell);
        Assert.NotNull(viewModel.Enhanced);
        Assert.Same(viewModel.Terminal, viewModel.Enhanced!.Workspace.Terminal);
        Assert.Same(viewModel.Activity, viewModel.Enhanced.Workspace.Activity);

        viewModel.ToggleDebugPanelCommand.Execute(null);
        var debug = viewModel.Debug;
        Assert.NotNull(debug);
        Assert.True(debug!.IsPanelVisible);

        viewModel.Terminal!.Input = "status";
        await viewModel.Terminal.SubmitCommand.ExecuteAsync(null);
        viewModel.Terminal.Input = "draft";
        var terminalViewModel = viewModel.Terminal;
        var lines = terminalViewModel.Lines.ToArray();
        var history = terminal.History.Entries.ToArray();

        var enhanced = await selection.SelectAsync(
            InterfaceKind.Enhanced,
            TestContext.Current.CancellationToken);

        Assert.True(enhanced.IsSuccess);
        Assert.Equal(InterfaceKind.Enhanced, viewModel.ActiveInterface);
        Assert.False(viewModel.IsClassicShell);
        Assert.True(viewModel.IsEnhancedShell);
        Assert.Same(terminalViewModel, viewModel.Terminal);
        Assert.Same(terminalViewModel, viewModel.Enhanced!.Workspace.Terminal);
        Assert.Same(debug, viewModel.Debug);
        Assert.True(viewModel.Debug!.IsPanelVisible);
        Assert.Equal("draft", viewModel.Terminal!.Input);
        Assert.Equal(lines, viewModel.Terminal.Lines);
        Assert.Equal(history, terminal.History.Entries);
        var enhancedShell = viewModel.Enhanced!;
        enhancedShell.ShowSettingsCommand.Execute(null);
        Assert.True(enhancedShell.IsSettingsPage);

        var classic = await selection.SelectAsync(
            InterfaceKind.Classic,
            TestContext.Current.CancellationToken);

        Assert.True(classic.IsSuccess);
        Assert.Equal(InterfaceKind.Classic, viewModel.ActiveInterface);
        Assert.True(viewModel.IsClassicShell);
        Assert.Same(terminalViewModel, viewModel.Terminal);
        Assert.Same(enhancedShell, viewModel.Enhanced);
        Assert.True(viewModel.Enhanced!.IsSettingsPage);
        Assert.Equal("draft", viewModel.Terminal!.Input);
        Assert.Equal(lines, viewModel.Terminal.Lines);
    }

    [Fact]
    public void ToggleDebugPanel_BeforeStartupDismisses_IsDisabledAndDoesNotOpenPanel()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel();
        using var viewModel = new MainWindowViewModel(startup, new ImmediateDispatcher());
        viewModel.AttachGame(game, new FakeTerminal(), new TerminalCommandCatalog([]));

        Assert.NotNull(viewModel.Debug);
        Assert.False(viewModel.Debug!.IsPanelVisible);
        Assert.False(viewModel.ToggleDebugPanelCommand.CanExecute(null));

        viewModel.ToggleDebugPanelCommand.Execute(null);
        Assert.False(viewModel.Debug.IsPanelVisible);
    }

    [Fact]
    public void ToggleDebugPanel_AfterStartupDismisses_TogglesPanel()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel(startWithAnimation: false);
        startup.Skip();
        startup.Dismiss();
        using var viewModel = new MainWindowViewModel(startup, new ImmediateDispatcher());
        viewModel.AttachGame(game, new FakeTerminal(), new TerminalCommandCatalog([]));

        Assert.True(viewModel.ToggleDebugPanelCommand.CanExecute(null));
        viewModel.ToggleDebugPanelCommand.Execute(null);
        Assert.True(viewModel.Debug!.IsPanelVisible);
        viewModel.ToggleDebugPanelCommand.Execute(null);
        Assert.False(viewModel.Debug.IsPanelVisible);
    }

    [Fact]
    public void StartupRestart_WhenDebugPanelOpen_HidesPanelAndDisablesToggle()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel(startWithAnimation: false);
        startup.Skip();
        startup.Dismiss();
        using var viewModel = new MainWindowViewModel(startup, new ImmediateDispatcher());
        viewModel.AttachGame(game, new FakeTerminal(), new TerminalCommandCatalog([]));
        viewModel.ToggleDebugPanelCommand.Execute(null);
        Assert.True(viewModel.Debug!.IsPanelVisible);

        startup.RestartCommand.Execute(null);

        Assert.False(viewModel.Debug.IsPanelVisible);
        Assert.False(viewModel.ToggleDebugPanelCommand.CanExecute(null));
    }

    [Fact]
    public void Dispose_WhenCalled_StopsApplyingUpdates()
    {
        var game = new FakeGame();
        var terminal = new FakeTerminal();
        var viewModel = new MainWindowViewModel(new StartupViewModel(), new ImmediateDispatcher());
        viewModel.AttachGame(game, terminal, new TerminalCommandCatalog([]));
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
