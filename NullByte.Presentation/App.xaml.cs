using ControlzEx.Theming;
using MahApps.Metro.Theming;
using NullByte.Presentation.Application;
using NullByte.Presentation.Application.Composition;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Startup;
using System.ComponentModel;
using System.Windows.Threading;

namespace NullByte.Presentation;

public partial class App : System.Windows.Application
{
    private ApplicationComposition? composition;
    private StartupViewModel? startup;
    private CancellationTokenSource? shutdownCancellation;
    private Task? startupTask;
    private bool gameStarted;
    private bool shutdownStarted;
    private bool shutdownCompleted;

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        base.OnStartup(e);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        ThemeManager.Current.RegisterLibraryThemeProvider(MahAppsLibraryThemeProvider.DefaultInstance);
        var settings = new SettingsService();
        var initialSettings = settings.Load();
        ThemeManager.Current.ChangeTheme(
            this,
            ThemeKinds.ParseOrDefault(initialSettings.Theme) == AppTheme.Light ? "Light.Green" : "Dark.Green");
        var uiDispatcher = new UIDispatcher(Dispatcher);
        startup = new StartupViewModel();
        shutdownCancellation = new CancellationTokenSource();
        composition = new ApplicationComposition(
            startup,
            settings,
            uiDispatcher,
            initialSettings.Interface,
            exitApplication: () => Dispatcher.BeginInvoke(new Action(() => MainWindow?.Close())));
        startup.RevealRequested += OnStartupRevealRequested;
        var window = new ShellWindow();
        window.Closing += OnMainWindowClosing;
        MainWindow = window;
        if (initialSettings.SkipStartupAnimation)
            startup.SkipStartup();
        window.DataContext = composition.Host;
        window.Show();
    }

    protected override void OnExit(System.Windows.ExitEventArgs e)
    {
        composition?.Dispose();
        composition = null;
        shutdownCancellation?.Dispose();
        shutdownCancellation = null;
        base.OnExit(e);
    }

    private async void OnStartupRevealRequested(object? sender, EventArgs e)
    {
        if (gameStarted)
            return;

        gameStarted = true;
        startupTask = composition?.InitializeAsync(shutdownCancellation?.Token ?? CancellationToken.None)
            ?? Task.CompletedTask;
        await startupTask;
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (shutdownCompleted)
            return;

        e.Cancel = true;
        if (shutdownStarted)
            return;

        shutdownStarted = true;
        _ = CompleteShutdownAsync();
    }

    private async Task CompleteShutdownAsync()
    {
        shutdownCancellation?.Cancel();
        if (startupTask is not null)
        {
            try
            {
                await startupTask;
            }
            catch (Exception)
            {
            }
        }

        if (composition is null)
        {
            FinishShutdown();
            return;
        }

        composition.Dialogs.CancelActive();
        if (!await composition.ConfirmShutdownAsync())
        {
            shutdownStarted = false;
            return;
        }

        var error = await composition.ShutdownAutosaveAsync();
        if (error is not null)
        {
            await composition.Dialogs.ShowErrorAsync(
                "Autosave failed",
                "The game could not be saved while closing. " +
                $"Your most recent autosave may be older than your current progress.\n\n{error}");
        }

        FinishShutdown();
    }

    private void FinishShutdown()
    {
        shutdownCompleted = true;
        _ = Dispatcher.BeginInvoke(new Action(() => MainWindow?.Close()));
    }
}
