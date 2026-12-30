using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Application;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Classic;
using NullByte.Presentation.Interfaces.Classic.ViewModels;
using NullByte.Presentation.Interfaces.Enhanced;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Startup;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class MainWindowViewModelTests
{
    [Fact]
    public void AttachPresentation_WithClassicRoot_ExposesActiveRootAndBindsSharedState()
    {
        var game = new FakeGame();
        var terminal = new FakeTerminal();
        var startup = new StartupViewModel();
        using var terminalViewModel = new TerminalViewModel(
            game,
            terminal,
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var classic = new ClassicInterfaceComposition(
            game,
            terminalViewModel,
            activity,
            startup,
            new ImmediateDispatcher());
        using var debug = new DebugViewModel(game, new ImmediateDispatcher());
        var selection = new StubInterfaceSelection(InterfaceKind.Classic);
        using var host = new MainWindowViewModel(startup);
        var activeRootChanged = false;
        var classicRootChanged = false;
        var enhancedRootChanged = false;
        host.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.ActiveRoot))
                activeRootChanged = true;
            if (e.PropertyName == nameof(MainWindowViewModel.ClassicRoot))
                classicRootChanged = true;
            if (e.PropertyName == nameof(MainWindowViewModel.EnhancedRoot))
                enhancedRootChanged = true;
        };

        host.AttachPresentation(selection, debug, [classic]);

        Assert.True(activeRootChanged);
        Assert.True(classicRootChanged);
        Assert.True(enhancedRootChanged);
        Assert.Same(classic.Root, host.ActiveRoot);
        Assert.Same(classic.Root, host.ClassicRoot);
        Assert.Null(host.EnhancedRoot);
        Assert.True(host.IsClassicShell);
        Assert.Same(debug, host.Debug);
        Assert.Same(terminalViewModel, classic.Root.Terminal);
        Assert.Same(activity, classic.Root.Activity);

        game.Publish(FakeGame.CreateView(new PlayerView(5m, "home", "home", string.Empty, 1, 0d)));
        Assert.Contains("$5.00", classic.Root.Status.PlayerStatus);

        terminal.PublishNotification(new TerminalEntry("hello", TerminalEntryKind.Output));
        Assert.Contains(terminalViewModel.Lines, line => line.Text == "hello");
    }

    [Fact]
    public void AttachPresentation_WhenCalledTwice_ThrowsInvalidOperationException()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel();
        using var terminalViewModel = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var classic = new ClassicInterfaceComposition(
            game,
            terminalViewModel,
            activity,
            startup,
            new ImmediateDispatcher());
        using var debug = new DebugViewModel(game, new ImmediateDispatcher());
        using var host = new MainWindowViewModel(startup);
        var selection = new StubInterfaceSelection(InterfaceKind.Classic);
        host.AttachPresentation(selection, debug, [classic]);

        Assert.Throws<InvalidOperationException>(() =>
            host.AttachPresentation(selection, debug, [classic]));
    }

    [Fact]
    public async Task AttachPresentation_WhenSelectionChanges_SwitchesRootsWhilePreservingSharedState()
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
        settings.Save(new PresentationSettings
        {
            AutosaveEnabled = false,
            SaveOnCloseAndLoadOnStart = false
        });
        using var selection = new InterfaceSelectionService(game, settings, new ImmediateDispatcher());
        var startup = new StartupViewModel(startWithAnimation: false);
        startup.Skip();
        startup.Dismiss();
        using var terminalViewModel = new TerminalViewModel(
            game,
            terminal,
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var classic = new ClassicInterfaceComposition(
            game,
            terminalViewModel,
            activity,
            startup,
            new ImmediateDispatcher());
        using var session = new GameSession(game);
        using var enhanced = new EnhancedInterfaceComposition(
            session,
            terminalViewModel,
            activity,
            selection,
            saves: null,
            new ImmediateDispatcher(),
            settings: settings);
        using var debug = new DebugViewModel(game, new ImmediateDispatcher());
        using var host = new MainWindowViewModel(startup);
        host.AttachPresentation(selection, debug, [classic, enhanced]);

        Assert.Equal(InterfaceKind.Classic, host.ActiveInterface);
        Assert.IsType<ClassicShellViewModel>(host.ActiveRoot);
        Assert.Same(classic.Root, host.ClassicRoot);
        Assert.Same(enhanced.Root, host.EnhancedRoot);
        Assert.Same(classic.Root, host.ActiveRoot);
        Assert.Same(terminalViewModel, enhanced.Root.Workspace.Terminal);
        Assert.Same(activity, enhanced.Root.Workspace.Activity);
        Assert.False(enhanced.Root.Settings.AutosaveEnabled);
        Assert.False(enhanced.Root.Settings.SaveOnCloseAndLoadOnStart);

        host.ToggleDebugPanelCommand.Execute(null);
        Assert.True(host.Debug!.IsPanelVisible);

        terminalViewModel.Input = "status";
        await terminalViewModel.SubmitCommand.ExecuteAsync(null);
        terminalViewModel.Input = "draft";
        var lines = terminalViewModel.Lines.ToArray();
        var history = terminal.History.Entries.ToArray();

        var enhancedResult = await selection.SelectAsync(
            InterfaceKind.Enhanced,
            TestContext.Current.CancellationToken);

        Assert.True(enhancedResult.IsSuccess);
        Assert.Equal(InterfaceKind.Enhanced, host.ActiveInterface);
        Assert.IsType<EnhancedShellViewModel>(host.ActiveRoot);
        Assert.Same(enhanced.Root, host.ActiveRoot);
        Assert.Same(classic.Root, host.ClassicRoot);
        Assert.Same(terminalViewModel, enhanced.Root.Workspace.Terminal);
        Assert.Same(debug, host.Debug);
        Assert.True(host.Debug.IsPanelVisible);
        Assert.Equal("draft", terminalViewModel.Input);
        Assert.Equal(lines, terminalViewModel.Lines);
        Assert.Equal(history, terminal.History.Entries);
        enhanced.Root.ShowSettingsCommand.Execute(null);
        Assert.True(enhanced.Root.IsSettingsPage);

        var classicResult = await selection.SelectAsync(
            InterfaceKind.Classic,
            TestContext.Current.CancellationToken);

        Assert.True(classicResult.IsSuccess);
        Assert.Equal(InterfaceKind.Classic, host.ActiveInterface);
        Assert.Same(classic.Root, host.ActiveRoot);
        Assert.Same(enhanced.Root, host.EnhancedRoot);
        Assert.True(enhanced.Root.IsSettingsPage);
        Assert.Equal("draft", terminalViewModel.Input);
        Assert.Equal(lines, terminalViewModel.Lines);
    }

    [Fact]
    public void ToggleDebugPanel_BeforeStartupDismisses_IsDisabledAndDoesNotOpenPanel()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel();
        using var terminalViewModel = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var classic = new ClassicInterfaceComposition(
            game,
            terminalViewModel,
            activity,
            startup,
            new ImmediateDispatcher());
        using var debug = new DebugViewModel(game, new ImmediateDispatcher());
        using var host = new MainWindowViewModel(startup);
        host.AttachPresentation(new StubInterfaceSelection(InterfaceKind.Classic), debug, [classic]);

        Assert.NotNull(host.Debug);
        Assert.False(host.Debug!.IsPanelVisible);
        Assert.False(host.ToggleDebugPanelCommand.CanExecute(null));

        host.ToggleDebugPanelCommand.Execute(null);
        Assert.False(host.Debug.IsPanelVisible);
    }

    [Fact]
    public void ToggleDebugPanel_AfterStartupDismisses_TogglesPanel()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel(startWithAnimation: false);
        startup.Skip();
        startup.Dismiss();
        using var terminalViewModel = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var classic = new ClassicInterfaceComposition(
            game,
            terminalViewModel,
            activity,
            startup,
            new ImmediateDispatcher());
        using var debug = new DebugViewModel(game, new ImmediateDispatcher());
        using var host = new MainWindowViewModel(startup);
        host.AttachPresentation(new StubInterfaceSelection(InterfaceKind.Classic), debug, [classic]);

        Assert.True(host.ToggleDebugPanelCommand.CanExecute(null));
        host.ToggleDebugPanelCommand.Execute(null);
        Assert.True(host.Debug!.IsPanelVisible);
        host.ToggleDebugPanelCommand.Execute(null);
        Assert.False(host.Debug.IsPanelVisible);
    }

    [Fact]
    public void StartupRestart_WhenDebugPanelOpen_HidesPanelAndDisablesToggle()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel(startWithAnimation: false);
        startup.Skip();
        startup.Dismiss();
        using var terminalViewModel = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var classic = new ClassicInterfaceComposition(
            game,
            terminalViewModel,
            activity,
            startup,
            new ImmediateDispatcher());
        using var debug = new DebugViewModel(game, new ImmediateDispatcher());
        using var host = new MainWindowViewModel(startup);
        host.AttachPresentation(new StubInterfaceSelection(InterfaceKind.Classic), debug, [classic]);
        host.ToggleDebugPanelCommand.Execute(null);
        Assert.True(host.Debug!.IsPanelVisible);

        startup.RestartCommand.Execute(null);

        Assert.False(host.Debug.IsPanelVisible);
        Assert.False(host.ToggleDebugPanelCommand.CanExecute(null));
    }

    [Fact]
    public void Dispose_WhenCalled_UnsubscribesFromSelectionChanges()
    {
        var game = new FakeGame();
        var startup = new StartupViewModel();
        using var terminalViewModel = new TerminalViewModel(
            game,
            new FakeTerminal(),
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(game));
        using var activity = new ActivityPresenter(game, new ImmediateDispatcher());
        using var classic = new ClassicInterfaceComposition(
            game,
            terminalViewModel,
            activity,
            startup,
            new ImmediateDispatcher());
        using var debug = new DebugViewModel(game, new ImmediateDispatcher());
        var selection = new StubInterfaceSelection(InterfaceKind.Classic);
        var host = new MainWindowViewModel(startup);
        host.AttachPresentation(selection, debug, [classic]);

        host.Dispose();
        selection.SetEffective(InterfaceKind.Enhanced);

        Assert.Equal(InterfaceKind.Classic, host.ActiveInterface);
    }
}
