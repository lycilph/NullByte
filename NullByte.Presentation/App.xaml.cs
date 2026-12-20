using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.ViewModels;
using NullByte.Scripting;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.Presentation;

public partial class App : Application
{
    private GameRuntime? runtime;
    private ProgressionRuleService? rules;
    private CommandTerminal? terminal;
    private MainWindowViewModel? viewModel;
    private bool gameStarted;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        var startup = new StartupViewModel();
        viewModel = new MainWindowViewModel(startup, new DispatcherUiDispatcher(Dispatcher));
        startup.RevealRequested += OnStartupRevealRequested;
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        viewModel?.Dispose();
        terminal?.Dispose();
        rules?.Dispose();
        runtime?.Dispose();
        base.OnExit(e);
    }

    private void OnStartupRevealRequested(object? sender, EventArgs e)
    {
        if (gameStarted)
            return;

        gameStarted = true;
        runtime = new GameRuntime();
        rules = new ProgressionRuleService(runtime);
        var scripts = new ScriptHost(runtime);
        terminal = new CommandTerminal(runtime, scripts);
        viewModel?.AttachGame(runtime, terminal);
    }
}
