using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Content;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.ViewModels;
using NullByte.Scripting;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.Presentation;

public partial class App : Application
{
    private GameSession? session;
    private ProgressionRuleService? rules;
    private CommandTerminal? terminal;
    private MainWindowViewModel? viewModel;
    private InterfaceSelectionService? interfaceSelection;
    private ISettingsService? settings;
    private string? initialInterfacePreference;
    private UIDispatcher? uiDispatcher;
    private bool gameStarted;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        settings = new SettingsService();
        initialInterfacePreference = settings.Load().Interface;
        uiDispatcher = new UIDispatcher(Dispatcher);
        var startup = new StartupViewModel();
        viewModel = new MainWindowViewModel(startup, uiDispatcher);
        startup.RevealRequested += OnStartupRevealRequested;
        var window = new ShellWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        viewModel?.Dispose();
        interfaceSelection?.Dispose();
        terminal?.Dispose();
        rules?.Dispose();
        session?.Dispose();
        base.OnExit(e);
    }

    private void OnStartupRevealRequested(object? sender, EventArgs e)
    {
        if (gameStarted)
            return;

        gameStarted = true;
        var setup = new ContentLoader().LoadDefault();
        session = new GameSession(new GameRuntime(setup));
        rules = new ProgressionRuleService(session);
        var scripts = new ScriptHost(session);
        var saveDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NullByte",
            "saves");
        var saves = new SaveGameService(
            saveDirectory,
            snapshot => new GameRuntime(setup, GameLoopOptions.Default, snapshot));
        interfaceSelection = new InterfaceSelectionService(
            session,
            settings ?? new SettingsService(),
            uiDispatcher ?? new UIDispatcher(Dispatcher),
            initialInterfacePreference);
        terminal = new CommandTerminal(
            session,
            scripts,
            saves,
            () => Dispatcher.BeginInvoke(new Action(Shutdown)),
            interfaceSelection);
        viewModel?.AttachGame(session, terminal, terminal.Catalog, saves, interfaceSelection);
    }
}
