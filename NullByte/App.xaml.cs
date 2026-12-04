using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using NullByte.Core.Terminal;
using NullByte.Navigation;
using NullByte.Services;
using NullByte.ViewModels.Settings;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;
using NullByte.Views.Shell;
using NullByte.Views.Startup;

namespace NullByte;

public partial class App : System.Windows.Application
{
    private IServiceProvider? services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        services = ConfigureServices();

        var settingsStore = services.GetRequiredService<ISettingsStore>();
        var themeService = services.GetRequiredService<IThemeService>();
        var settings = settingsStore.Load();

        var shell = services.GetRequiredService<ShellWindow>();
        shell.DataContext = services.GetRequiredService<ShellViewModel>();
        MainWindow = shell;

        // MetroWindow subscribes to MahApps theme changes in its own Loaded handler.
        // Apply the saved theme from a later Loaded handler so its caption buttons
        // receive the initial theme update as well.
        shell.Loaded += (_, _) => themeService.Apply(settings.Theme);

        if (settings.ShowStartupAnimation)
        {
            themeService.Apply(settings.Theme);

            var startupWindow = new StartupWindow
            {
                DataContext = new StartupViewModel()
            };
            startupWindow.Show();

            try
            {
                await ((StartupViewModel)startupWindow.DataContext).RunAsync();
            }
            finally
            {
                startupWindow.Close();
            }
        }

        shell.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        (services as IDisposable)?.Dispose();
        base.OnExit(e);
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<ITerminalCommandDispatcher, TerminalCommandDispatcher>();
        services.AddSingleton<ITerminalSession, TerminalSession>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<ShellViewModel>();

        services.AddTransient<WorkspaceViewModel>();
        services.AddTransient<WorkspaceMenuViewModel>();
        services.AddTransient<TerminalViewModel>();
        services.AddTransient<StatsViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<ShellWindow>();

        return services.BuildServiceProvider();
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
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
