using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;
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
    private bool gameStarted;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        var startup = new StartupViewModel();
        viewModel = new MainWindowViewModel(startup, new UIDispatcher(Dispatcher));
        startup.RevealRequested += OnStartupRevealRequested;
        var window = new ShellWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        viewModel?.Dispose();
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
        session = new GameSession(new GameRuntime());
        rules = new ProgressionRuleService(session);
        var scripts = new ScriptHost(session);
        var saveDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NullByte",
            "saves");
        var saves = new SaveGameService(
            saveDirectory,
            snapshot => new GameRuntime(GameSetup.Starter, GameLoopOptions.Default, snapshot));
        var commandTerminal = new CommandTerminal(
            session,
            scripts,
            saves,
            () => Dispatcher.BeginInvoke(new Action(Shutdown)));
        terminal = commandTerminal;
        viewModel?.AttachGame(session, commandTerminal, commandTerminal.Catalog, saves);
    }
}
