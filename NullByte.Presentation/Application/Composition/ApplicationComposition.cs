using MahApps.Metro.Controls.Dialogs;
using NullByte.Core.Runtime;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Application.Theme;
using NullByte.Presentation.Content;
using NullByte.Presentation.ContentEditor.Framework;
using NullByte.Presentation.Interfaces.Classic;
using NullByte.Presentation.Interfaces.Enhanced;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.ViewModels;
using NullByte.Presentation.Startup;
using NullByte.Presentation.Terminal;
using NullByte.Scripting;
using System.Diagnostics;
using System.IO;

namespace NullByte.Presentation.Application.Composition;

/// <summary>
/// Owns application-wide runtime and presentation composition: game session,
/// services, shared presenters and the Classic/Enhanced interface compositions.
/// </summary>
public sealed class ApplicationComposition : IDisposable
{
    private readonly ISettingsService settings;
    private readonly IDispatcher dispatcher;
    private readonly string? initialInterfacePreference;
    private readonly string saveDirectory;
    private readonly Action? exitApplication;
    private readonly List<IInterfacePresentation> interfaces = [];
    private GameSession? session;
    private CommandTerminal? terminal;
    private ScriptRuntime? scriptRuntime;
    private AutosaveService? autosave;
    private InterfaceSelectionService? interfaceSelection;
    private ActivityPresenter? activity;
    private TerminalViewModel? terminalViewModel;
    private ActivityBlockingBinding? activityBinding;
    private DebugViewModel? debug;
    private ContentEditorHostViewModel? contentEditor;
    private int disposed;

    public ApplicationComposition(
        StartupViewModel startup,
        ISettingsService settings,
        IDispatcher dispatcher,
        string? initialInterfacePreference = null,
        string? saveDirectory = null,
        Action? exitApplication = null,
        IDialogService? dialogService = null)
    {
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.settings = settings;
        this.dispatcher = dispatcher;
        this.initialInterfacePreference = initialInterfacePreference;
        this.saveDirectory = saveDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NullByte",
            "saves");
        this.exitApplication = exitApplication;
        Host = new MainWindowViewModel(startup)
        {
            ActiveInterface = InterfaceKinds.ParseOrDefault(initialInterfacePreference),
            ActiveTheme = settings.Theme
        };
        settings.Changed += OnSettingsChanged;
        Dialogs = dialogService ?? new MahAppsDialogService(DialogCoordinator.Instance, () => Host);
    }

    public MainWindowViewModel Host { get; }

    public IDialogService Dialogs { get; }

    public bool IsInitialized => session is not null;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref disposed) != 0, this);
        if (session is not null)
            throw new InvalidOperationException("The application is already initialized.");

        var setup = new ContentLoader().LoadDefault();
        var loopMonitor = new GameLoopMonitor();
        var loopOptions = GameLoopOptions.Default with { Monitor = loopMonitor };
        var saves = new SaveGameService(
            saveDirectory,
            snapshot => new GameRuntime(setup, loopOptions, snapshot));
        var restore = await AutosaveService.RestoreAsync(
            saves,
            () => new GameRuntime(setup, loopOptions),
            settings.SaveOnCloseAndLoadOnStart);
        if (cancellationToken.IsCancellationRequested)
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
            mode => new GameRuntime(setup with { Mode = mode }, loopOptions));
        interfaceSelection = new InterfaceSelectionService(
            session,
            settings,
            dispatcher,
            initialInterfacePreference);
        autosave = new AutosaveService(
            saves,
            settings,
            session,
            automaticWritesBlocked: restore.AutomaticWritesBlocked);

        EnhancedInterfaceComposition? enhanced = null;
        Task OpenEditorAsync(string path) =>
            enhanced?.OpenEditorPathAsync(path) ?? Task.CompletedTask;
        terminal = new CommandTerminal(
            session,
            scriptRuntime,
            saves,
            exitApplication,
            interfaceSelection,
            newGames,
            path => dispatcher.Post(() => _ = OpenEditorAsync(path)));
        activity = new ActivityPresenter(session, dispatcher);
        terminalViewModel = new TerminalViewModel(
            session,
            terminal,
            dispatcher,
            terminal.Catalog,
            new TerminalCompletionContext(session, saves),
            newGames)
        {
            IsBlocked = activity.IsBlocking
        };
        var startupNotice = restore.Error is null
            ? null
            : $"Autosave could not be loaded: {restore.Error.Message} " +
              "A new game was started and automatic saves are disabled for this run.";
        if (!string.IsNullOrWhiteSpace(startupNotice))
            terminalViewModel.Lines.Add(new TerminalEntry(startupNotice, TerminalEntryKind.System));
        debug = new DebugViewModel(session, dispatcher, loopMonitor);
        contentEditor = new ContentEditorHostViewModel(ContentEditorContentRoot.ResolveDefault(), dialogs: Dialogs);
        activityBinding = new ActivityBlockingBinding(activity, terminalViewModel);

        var classic = new ClassicInterfaceComposition(
            session,
            terminalViewModel,
            activity,
            Host.Startup,
            dispatcher);
        var enhancedComposition = new EnhancedInterfaceComposition(
            session,
            terminalViewModel,
            activity,
            interfaceSelection,
            saves,
            dispatcher,
            settings,
            newGames,
            scriptRuntime,
            Dialogs);
        enhanced = enhancedComposition;
        interfaces.Add(classic);
        interfaces.Add(enhancedComposition);
        Host.AttachPresentation(interfaceSelection, debug, interfaces, contentEditor);

        _ = WarmUpInterfaceAsync(enhancedComposition);
        await scriptRuntime.RestartPendingAsync();
        autosave.Start();
    }

    public async Task<bool> ConfirmShutdownAsync()
    {
        if (contentEditor is not null && !await contentEditor.ConfirmShutdownAsync())
            return false;

        foreach (var presentation in interfaces)
        {
            if (!await presentation.ConfirmShutdownAsync().ConfigureAwait(false))
                return false;
        }

        return true;
    }

    public async Task<string?> ShutdownAutosaveAsync()
    {
        if (autosave is null)
            return null;

        try
        {
            await autosave.ShutdownAsync();
            return null;
        }
        catch (Exception exception)
        {
            return exception.Message;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        settings.Changed -= OnSettingsChanged;
        Dialogs.CancelActive();
        Host.Dispose();
        activityBinding?.Dispose();
        foreach (var presentation in interfaces)
            presentation.Dispose();
        interfaces.Clear();
        terminalViewModel?.Dispose();
        debug?.Dispose();
        activity?.Dispose();
        interfaceSelection?.Dispose();
        autosave?.Dispose();
        terminal?.Dispose();
        scriptRuntime?.Dispose();
        session?.Dispose();
    }

    private void OnSettingsChanged()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var theme = settings.Theme;
        dispatcher.Post(() =>
        {
            if (Volatile.Read(ref disposed) != 0)
                return;
            Host.ActiveTheme = theme;
        });
    }

    private static async Task WarmUpInterfaceAsync(IInterfacePresentation presentation)
    {
        try
        {
            await presentation.WarmUpAsync().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Trace.TraceWarning("Interface warm-up failed: {0}", exception.Message);
        }
    }
}
