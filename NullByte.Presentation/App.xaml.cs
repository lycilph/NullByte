using System.Windows;
using System.Windows.Threading;
using NullByte.Core.Runtime;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.ViewModels;
using NullByte.Scripting;

namespace NullByte.Presentation;

public partial class App : Application
{
    private GameRuntime? runtime;
    private MainWindowViewModel? viewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        runtime = new GameRuntime();
        var scripts = new ScriptHost(runtime);
        var terminal = new CommandTerminal(runtime, scripts);
        viewModel = new MainWindowViewModel(runtime, terminal);
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        viewModel?.Dispose();
        runtime?.Dispose();
        base.OnExit(e);
    }
}
