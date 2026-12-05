using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NullByte.Core.Content;
using NullByte.Core.GameSessions;
using NullByte.Core.Persistence;
using NullByte.Core.Terminal;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Persistence;
using NullByte.Navigation;
using NullByte.Services;
using NullByte.ViewModels.Settings;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Workspace;
using NullByte.Views.Shell;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;

namespace NullByte;

public partial class App : System.Windows.Application
{
    private IServiceProvider? services;
    private bool shutdownInProgress;
    private bool shutdownComplete;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        services = ConfigureServices();

        try
        {
            await services.GetRequiredService<IGameSession>().StartNewGameAsync();
        }
        catch (Exception exception)
        {
            HandleUnhandledException(exception);
            try
            {
                await DisposeServicesAsync();
            }
            catch (Exception disposalException)
            {
                HandleUnhandledException(disposalException);
            }
            finally
            {
                Shutdown(1);
            }
            return;
        }

        var settingsStore = services.GetRequiredService<ISettingsStore>();
        var themeService = services.GetRequiredService<IThemeService>();
        var settings = settingsStore.Load();
        themeService.Apply(settings.Theme);

        var shell = services.GetRequiredService<ShellWindow>();
        shell.DataContext = services.GetRequiredService<ShellViewModel>();
        shell.Closing += OnMainWindowClosing;
        MainWindow = shell;

        // MetroWindow subscribes to MahApps theme changes in its own Loaded handler.
        // Reapply the saved theme after loading so its caption buttons receive the initial update.
        shell.Loaded += (_, _) => themeService.Apply(settings.Theme);
        shell.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
        base.OnExit(e);
    }

    private async void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (shutdownComplete)
            return;

        e.Cancel = true;
        if (shutdownInProgress)
            return;

        shutdownInProgress = true;
        try
        {
            await DisposeServicesAsync();
        }
        catch (Exception exception)
        {
            HandleUnhandledException(exception);
        }
        finally
        {
            shutdownComplete = true;
            if (sender is Window window)
                window.Close();
        }
    }

    private async Task DisposeServicesAsync()
    {
        var provider = services;
        services = null;
        if (provider is IAsyncDisposable asyncDisposable)
            await asyncDisposable.DisposeAsync();
        else
            (provider as IDisposable)?.Dispose();
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Debug);
            builder.AddDebug();
        });

        services.AddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton<IGameSession, GameSession>();
        services.AddSingleton<GameSaveSerializer>();
        services.AddSingleton<IGameSaveStore, GameSaveFileStore>();
        services.AddSingleton<GameSaveService>();
        services.AddSingleton<GameContentLoader>();
        services.AddSingleton<IGameRuntimeContentProvider, GameRuntimeContentProvider>();
        services.AddSingleton<IAuthoredContentLoader>(provider => provider.GetRequiredService<GameContentLoader>());
        services.AddSingleton<ITerminalCommandDispatcher, TerminalCommandDispatcher>();
        services.AddSingleton<ITerminalSession, TerminalSession>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<ShellViewModel>();

        services.AddTransient<StartupViewModel>();
        services.AddTransient<WorkspaceViewModel>();
#if DEBUG
        services.AddTransient<DeveloperToolsViewModel>();
#endif
        services.AddTransient<WorkspaceMenuViewModel>();
        services.AddTransient<TerminalViewModel>();
        services.AddTransient<StatsViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<ShellWindow>();

        return services.BuildServiceProvider();
    }

    private async void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleUnhandledException(e.Exception);
        e.Handled = true;
        try
        {
            await DisposeServicesAsync();
        }
        catch (Exception disposalException)
        {
            HandleUnhandledException(disposalException);
        }
        finally
        {
            Current.Shutdown(1);
        }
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
