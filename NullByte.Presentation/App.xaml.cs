using MahApps.Metro.Controls.Dialogs;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NullByte.Core.Gameplay;
using NullByte.Core.Integrations;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.Lifecycle;
using NullByte.Core.Narrative;
using NullByte.Core.Scripting;
using NullByte.Core.Terminal;
using NullByte.Infrastructure.Content;
using NullByte.Infrastructure.Integrations;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.Scripting.Runtime;
using NullByte.Scripting.LanguageService;
using NullByte.ViewModels.Editor;
using NullByte.ViewModels.Settings;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Startup;
using NullByte.ViewModels.Dialogue;
using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Workspace.Activities;
using NullByte.Views.Shell;
using System.ComponentModel;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.Presentation;

public partial class App : Application
{
    private IServiceProvider? services;
    private bool shutdownInProgress;
    private bool shutdownComplete;
    private IScriptLauncher? scriptLauncher;
    private IScriptProcessPersistence? scriptPersistence;
    private Action<int, string>? scriptOutputHandler;
    private Action<ScriptProcessInfo, Exception>? scriptFailedHandler;
    private Action<ScriptRestartOutcome>? scriptRestartHandler;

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
        themeService.Apply(settings.Theme);

        var autosaveService = services.GetRequiredService<AutosaveService>();
        Exception? autosaveRestoreError = null;
        var autosaveRestored = false;
        if (settings.SaveAndRestoreOnStartupShutdown)
        {
            var startupRestore = await autosaveService.RestoreAsync();
            autosaveRestoreError = startupRestore.Error;
            autosaveRestored = startupRestore.Restored;
        }

        if (!autosaveRestored)
        {
            var gameSpeed = GameSpeedOptions.Normalize(settings.GameSpeedMultiplier);
            services.GetRequiredService<IGameSession>().Current.Clock.SetSpeedMultiplier(gameSpeed);
        }

        var canWriteAutosave = autosaveRestoreError is null;
        autosaveService.Start(
            enablePeriodicAutosave: canWriteAutosave && settings.EnablePeriodicAutosave,
            saveOnShutdown: canWriteAutosave && settings.SaveAndRestoreOnStartupShutdown);

        var shell = services.GetRequiredService<ShellWindow>();
        shell.DataContext = services.GetRequiredService<ShellViewModel>();
        shell.Closing += OnMainWindowClosing;
        MainWindow = shell;

        shell.Loaded += (_, _) => themeService.Apply(settings.Theme);
        shell.Show();

        _ = WarmUpLanguageServiceAsync(services.GetRequiredService<IScriptLanguageService>());

        if (settings.StartExternalIntegrationOnStartup)
        {
            try
            {
                await services.GetRequiredService<IExternalIntegrationHost>().StartAsync();
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Could not start the external integration on startup: {0}", exception);
            }
        }

        if (autosaveRestoreError is not null)
        {
            await shell.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            await services.GetRequiredService<IUserDialogService>().ShowErrorAsync(
                "Autosave could not be loaded",
                $"A new game has been started. The existing autosave has been preserved and automatic saving is disabled for this session so it cannot be overwritten.\n\n{autosaveRestoreError.Message}");
        }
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

        // Guarded close (editor spec §5.4): dirty editor documents ask first.
        // Declining aborts the close entirely; the window stays open and a later
        // close attempt retries the prompt.
        var editor = services?.GetService<EditorWorkspaceViewModel>();
        if (editor is not null)
        {
            bool mayClose;
            try
            {
                mayClose = await editor.ConfirmCloseAsync();
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError("Editor close confirmation failed: {0}", exception);
                mayClose = true;
            }

            if (!mayClose)
            {
                shutdownInProgress = false;
                return;
            }
        }

        var autosaveService = services?.GetService<AutosaveService>();
        var dialogs = services?.GetService<IUserDialogService>();
        try
        {
            await DisposeServicesAsync();
            if (autosaveService?.ShutdownSaveError is { } saveError && dialogs is not null)
            {
                await dialogs.ShowErrorAsync(
                    "Final autosave failed",
                    $"The game could not be saved while closing. Your most recent successful autosave may be older than your current progress.\n\n{saveError.Message}");
            }
        }
        catch (Exception exception)
        {
            HandleUnhandledException(exception);
        }
        finally
        {
            shutdownComplete = true;
            if (sender is Window window)
            {
                // Let the current Closing event unwind before initiating the final close.
                await window.Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(window.Close));
            }
        }
    }

    private static async Task WarmUpLanguageServiceAsync(IScriptLanguageService languageService)
    {
        if (languageService is not ScriptLanguageService roslyn)
            return;

        try
        {
            await roslyn.WarmUpAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Roslyn language-service warm-up failed: {0}", exception);
        }
    }

    private async Task DisposeServicesAsync()
    {
        // Stop script-process output before the provider (and the terminal
        // session it owns) is disposed.
        if (scriptLauncher is not null)
        {
            if (scriptOutputHandler is not null)
                scriptLauncher.ProcessOutput -= scriptOutputHandler;
            if (scriptFailedHandler is not null)
                scriptLauncher.ProcessFailed -= scriptFailedHandler;
            scriptLauncher = null;
            scriptOutputHandler = null;
            scriptFailedHandler = null;
        }

        if (scriptPersistence is not null)
        {
            if (scriptRestartHandler is not null)
                scriptPersistence.ProcessRestartAttempted -= scriptRestartHandler;
            scriptPersistence = null;
            scriptRestartHandler = null;
        }

        var provider = services;
        services = null;
        if (provider is IAsyncDisposable asyncDisposable)
            await asyncDisposable.DisposeAsync();
        else
            (provider as IDisposable)?.Dispose();
    }

    private IServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Debug);
            builder.AddFilter(typeof(Game).FullName!, LogLevel.Trace);
            builder.AddDebug();
        });

        services.AddSingleton<IExternalIntegrationApplication>(provider => new ExternalIntegrationApplication(
            provider.GetRequiredService<IGameSession>(),
            provider.GetRequiredService<IScriptLanguageService>(),
            provider.GetRequiredService<IScriptSourceSnapshotProvider>(),
            provider.GetRequiredService<IScriptLauncher>()));
        services.AddSingleton<IExternalIntegrationHost, WebSocketExternalIntegrationHost>();
        services.AddSingleton<IVsCodeLauncher, VsCodeLauncher>();
        services.AddSingleton<GameSaveSerializer>();
        services.AddSingleton<GameSaveRestorer>(provider => new GameSaveRestorer(
            [],
            provider.GetRequiredService<IActivityCatalogProvider>(),
            provider.GetRequiredService<IInitialNetworkProvider>(),
            provider.GetRequiredService<INarrativeCatalogProvider>(),
            provider.GetRequiredService<IProgramCatalogProvider>(),
            provider.GetRequiredService<IProgressionCatalogProvider>()));
        services.AddSingleton<IGameSaveCoordinator, GameSaveCoordinator>();
        services.AddSingleton<AutosaveService>();
        services.AddSingleton<IAutosaveStatus>(provider => provider.GetRequiredService<AutosaveService>());
        services.AddSingleton<IAutosaveControl>(provider => provider.GetRequiredService<AutosaveService>());
        services.AddSingleton<IDialogCoordinator>(_ => DialogCoordinator.Instance);
        services.AddSingleton<IUserDialogService>(provider => new WpfUserDialogService(
            provider.GetRequiredService<IDialogCoordinator>(),
            () => provider.GetRequiredService<ShellViewModel>()));
        services.AddSingleton<IActiveActivityDialogService>(provider => new WpfActiveActivityDialogService(
            provider.GetRequiredService<IDialogCoordinator>(),
            () => provider.GetRequiredService<ShellViewModel>()));
        services.AddSingleton<ContentManifestProvider>();
        services.AddSingleton<IGameContentIdentityProvider>(provider =>
            provider.GetRequiredService<ContentManifestProvider>());
        services.AddSingleton<IGameSaveSlotStore, FileGameSaveSlotStore>();
        services.AddSingleton<IInitialNetworkProvider, NetworkContentProvider>();
        services.AddSingleton<IActivityCatalogProvider, ActivityCatalogProvider>();
        services.AddSingleton<IProgressionCatalogProvider, ProgressionCatalogProvider>();
        services.AddSingleton<IProgramCatalogProvider, ProgramCatalogProvider>();
        services.AddSingleton<INarrativeCatalogProvider, NarrativeCatalogProvider>();
        services.AddSingleton<IBalanceConfigProvider, BalanceConfigProvider>();
        services.AddSingleton(provider => new GameRuntimeOptions(
            logger: provider.GetRequiredService<ILoggerFactory>().CreateLogger<Game>()));
        services.AddSingleton<IGameFactory>(provider => new GameFactory(
            provider.GetRequiredService<IInitialNetworkProvider>(),
            provider.GetRequiredService<IBalanceConfigProvider>(),
            provider.GetRequiredService<IActivityCatalogProvider>(),
            provider.GetRequiredService<GameRuntimeOptions>(),
            provider.GetRequiredService<IProgramCatalogProvider>(),
            provider.GetRequiredService<IProgressionCatalogProvider>(),
            provider.GetRequiredService<INarrativeCatalogProvider>()));
        services.AddSingleton<IGameSession>(provider => new GameSession(provider.GetRequiredService<IGameFactory>().CreateNewGame()));
        services.AddSingleton(provider => new ScriptService(provider.GetRequiredService<IGameSession>()));
        services.AddSingleton<IScriptLanguageService, ScriptLanguageService>();
        services.AddSingleton<IScriptSourceSnapshotProvider, ScriptSourceSnapshotProvider>();
        services.AddSingleton<IScriptLauncher>(provider => provider.GetRequiredService<ScriptService>());
        services.AddSingleton<IScriptProcessPersistence>(provider => provider.GetRequiredService<ScriptService>());
        services.AddSingleton(provider =>
            RoutineRegistryFactory.CreateDefault(
                provider.GetRequiredService<IApplicationLifetime>(),
                provider.GetRequiredService<IScriptLauncher>()));
        services.AddSingleton<IRoutineDispatcher, RoutineDispatcher>();
        services.AddSingleton<ITerminalSession, TerminalSession>();
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ISettingsStore, JsonSettingsStore>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IApplicationLifetime, WpfApplicationLifetime>();
        services.AddSingleton<ShellViewModel>();
        services.AddSingleton<StatsViewModel>();
        services.AddSingleton<TerminalViewModel>();
        services.AddSingleton<JournalViewModel>();
        services.AddSingleton<DebugViewModel>();
        services.AddSingleton<EditorWorkspaceViewModel>();

        services.AddTransient<StartupViewModel>();
        services.AddTransient<SystemChannelViewModel>();
        services.AddTransient<WorkspaceViewModel>();
        services.AddTransient<WorkspaceMenuViewModel>();
        services.AddSingleton<BotnetPageViewModel>();
        services.AddSingleton<CloudServersPageViewModel>();
        services.AddTransient<DarkWebPageViewModel>();
        services.AddTransient<NetworkMapPageViewModel>();
        services.AddTransient<ActiveActivityViewModel>();
        services.AddTransient<WorkPageViewModel>();
        services.AddTransient<StudyPageViewModel>();
        services.AddTransient<TrainingPageViewModel>();
        services.AddTransient<CrimePageViewModel>();
        services.AddTransient<FactionsPageViewModel>();
        services.AddTransient<AugmentationsPageViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<ShellWindow>();

        var provider = services.BuildServiceProvider();

        // Launched script processes print into the terminal transcript;
        // failures are reported there too. Handlers are removed in
        // DisposeServicesAsync before the provider is disposed.
        scriptLauncher = provider.GetRequiredService<IScriptLauncher>();
        var terminalSession = provider.GetRequiredService<ITerminalSession>();
        scriptOutputHandler = (_, line) =>
            terminalSession.AppendOutput(new TerminalOutputEntry(line, TerminalOutputKind.Script));
        scriptFailedHandler = (info, exception) =>
            terminalSession.AppendOutput(new TerminalOutputEntry(
                $"Script {info.Pid} ({info.Filename}) failed: {exception.Message}", TerminalOutputKind.System));
        scriptLauncher.ProcessOutput += scriptOutputHandler;
        scriptLauncher.ProcessFailed += scriptFailedHandler;

        // Eagerly construct the editor workspace singleton so its terminal
        // `edit`-open subscription is attached before any terminal command can
        // be issued, even if the editor page has never been visited (spec §5.2).
        _ = provider.GetRequiredService<EditorWorkspaceViewModel>();

        // Scripts that were running when a save was written are started anew after it is loaded;
        // each attempt is reported in the transcript (restarts can fail, e.g. the file was deleted).
        scriptPersistence = provider.GetRequiredService<IScriptProcessPersistence>();
        scriptRestartHandler = outcome =>
        {
            terminalSession.AppendOutput(new TerminalOutputEntry(
                outcome.Describe(),
                TerminalOutputKind.System));
            foreach (var diagnostic in outcome.Result.Diagnostics)
                terminalSession.AppendOutput(new TerminalOutputEntry(diagnostic.ToString(), TerminalOutputKind.System));
        };
        scriptPersistence.ProcessRestartAttempted += scriptRestartHandler;

        return provider;
    }

    private async void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleUnhandledException(e.Exception);
        e.Handled = true;
        shutdownInProgress = true;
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
            // Application.Shutdown closes the main window itself; its Closing handler must not
            // start a second asynchronous close/disposal sequence.
            shutdownComplete = true;
            Current.Shutdown(1);
        }
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e) =>
        HandleUnhandledException(e.ExceptionObject as Exception);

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
