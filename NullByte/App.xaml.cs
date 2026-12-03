using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using NullByte.Navigation;
using NullByte.ViewModels;
using NullByte.Views;

namespace NullByte;

public partial class App : Application
{
    private IServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        _services = ConfigureServices();
        var shell = _services.GetRequiredService<ShellWindow>();
        shell.DataContext = _services.GetRequiredService<ShellViewModel>();
        MainWindow = shell;
        shell.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        (_services as IDisposable)?.Dispose();
        base.OnExit(e);
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ShellViewModel>();
        
        services.AddTransient<MainViewModel>();
        services.AddTransient<MainMenuViewModel>();
        services.AddTransient<MainTerminalViewModel>();
        services.AddTransient<MainStatsViewModel>();
        services.AddTransient<ShellWindow>();
        
        return services.BuildServiceProvider();
    }

    private static void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        HandleUnhandledException(e.Exception);
        e.Handled = true;
        Current.Shutdown(1);
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        HandleUnhandledException(e.ExceptionObject as Exception);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        HandleUnhandledException(e.Exception);
        e.SetObserved();
    }

    private static void HandleUnhandledException(Exception? exception)
    {
        if (exception is null) return;
        System.Diagnostics.Trace.TraceError("Unhandled application exception: {0}{1}{2}", exception.Message, Environment.NewLine, exception);
    }
}
