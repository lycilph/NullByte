using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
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
    private MainWindowViewModel? viewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        var window = new MainWindow();
        window.RevealRequested += OnStartupRevealRequested;
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        viewModel?.Dispose();
        rules?.Dispose();
        runtime?.Dispose();
        base.OnExit(e);
    }

    private void OnStartupRevealRequested(object? sender, EventArgs e)
    {
        if (runtime is not null || sender is not MainWindow window)
            return;

        runtime = new GameRuntime();
        rules = new ProgressionRuleService(runtime);
        var scripts = new ScriptHost(runtime);
        var terminal = new CommandTerminal(runtime, scripts);
        viewModel = new MainWindowViewModel(runtime, terminal);
        window.DataContext = viewModel;
    }
}
