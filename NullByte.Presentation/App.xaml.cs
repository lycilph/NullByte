using ControlzEx.Theming;
using MahApps.Metro.Controls.Dialogs;
using MahApps.Metro.Theming;
using NullByte.Core.Runtime;
using NullByte.Presentation.Content;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Scripting;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using NullByte.Presentation.Startup;
using NullByte.Presentation.ViewModels;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.Editor;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation;

public partial class App : System.Windows.Application
{
    private GameSession? session;
    private CommandTerminal? terminal;
    private MainWindowViewModel? viewModel;
    private InterfaceSelectionService? interfaceSelection;
    private ISettingsService? settings;
    private AutosaveService? autosave;
    private ScriptRuntime? scriptRuntime;
    private string? initialInterfacePreference;
    private UIDispatcher? uiDispatcher;
    private MahAppsDialogService? dialogs;
    private Task? startupTask;
    private bool gameStarted;
    private bool shutdownStarted;
    private bool shutdownCompleted;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));
        ThemeManager.Current.RegisterLibraryThemeProvider(MahAppsLibraryThemeProvider.DefaultInstance);
        ThemeManager.Current.ChangeTheme(this, "Dark.Green");
        settings = new SettingsService();
        var initialSettings = settings.Load();
        initialInterfacePreference = initialSettings.Interface;
        uiDispatcher = new UIDispatcher(Dispatcher);
        var startup = new StartupViewModel();
        viewModel = new MainWindowViewModel(startup, uiDispatcher);
        dialogs = new MahAppsDialogService(DialogCoordinator.Instance, () => viewModel);
        startup.RevealRequested += OnStartupRevealRequested;
        var window = new ShellWindow();
        window.Closing += OnMainWindowClosing;
        MainWindow = window;
        if (initialSettings.SkipStartupAnimation)
            startup.SkipStartup();
        window.DataContext = viewModel;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        dialogs?.CancelActive();
        viewModel?.Dispose();
        autosave?.Dispose();
        interfaceSelection?.Dispose();
        terminal?.Dispose();
        scriptRuntime?.Dispose();
        session?.Dispose();
        base.OnExit(e);
    }

    private async void OnStartupRevealRequested(object? sender, EventArgs e)
    {
        if (gameStarted)
            return;

        gameStarted = true;
        startupTask = InitializeGameAsync();
        await startupTask;
    }

    private async Task InitializeGameAsync()
    {
        var setup = new ContentLoader().LoadDefault();
        var saveDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NullByte",
            "saves");
        var saves = new SaveGameService(
            saveDirectory,
            snapshot => new GameRuntime(setup, GameLoopOptions.Default, snapshot));
        var loadedSettings = settings ?? new SettingsService();
        var restore = await AutosaveService.RestoreAsync(
            saves,
            () => new GameRuntime(setup),
            loadedSettings.SaveOnCloseAndLoadOnStart);
        if (shutdownStarted)
        {
            if (restore.Game is IDisposable disposable)
                disposable.Dispose();
            return;
        }

        session = new GameSession(restore.Game);
        scriptRuntime = new ScriptRuntime(session);
        var newGames = new NewGameService(
            session,
            scriptRuntime,
            saves,
            mode => new GameRuntime(setup with { Mode = mode }, GameLoopOptions.Default));
        interfaceSelection = new InterfaceSelectionService(
            session,
            loadedSettings,
            uiDispatcher ?? new UIDispatcher(Dispatcher),
            initialInterfacePreference);
        autosave = new AutosaveService(
            saves,
            loadedSettings,
            session,
            automaticWritesBlocked: restore.AutomaticWritesBlocked);
        terminal = new CommandTerminal(
            session,
            scriptRuntime,
            saves,
            () => Dispatcher.BeginInvoke(new Action(() => MainWindow?.Close())),
            interfaceSelection,
            newGames,
            path => Dispatcher.BeginInvoke(new Action(() => _ = viewModel?.OpenInEditorAsync(path))));
        var startupNotice = restore.Error is null
            ? null
            : $"Autosave could not be loaded: {restore.Error.Message} " +
              "A new game was started and automatic saves are disabled for this run.";
        viewModel?.AttachGame(
            session,
            terminal,
            terminal.Catalog,
            saves,
            interfaceSelection,
            loadedSettings,
            startupNotice,
            newGames,
            scriptRuntime,
            dialogs);
        if (viewModel?.Enhanced?.Editor is { } editor)
            _ = WarmUpLanguageServiceAsync(editor);
        await scriptRuntime.RestartPendingAsync();
        autosave.Start();
    }

    private static async Task WarmUpLanguageServiceAsync(EditorWorkspaceViewModel editor)
    {
        try
        {
            await editor.WarmUpLanguageAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceWarning("Roslyn language-service warm-up failed: {0}", exception);
        }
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
        string? error = null;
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

        dialogs?.CancelActive();
        if (viewModel is not null && !await viewModel.ConfirmEditorCloseAsync())
        {
            shutdownStarted = false;
            return;
        }

        try
        {
            if (autosave is not null)
                error = await autosave.ShutdownAsync();
        }
        catch (Exception exception)
        {
            error = exception.Message;
        }

        if (error is not null && dialogs is not null)
        {
            await dialogs.ShowErrorAsync(
                "Autosave failed",
                "The game could not be saved while closing. " +
                $"Your most recent autosave may be older than your current progress.\n\n{error}");
        }

        shutdownCompleted = true;
        _ = Dispatcher.BeginInvoke(new Action(() => MainWindow?.Close()));
    }
}
