using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Terminal;
using NullByte.Scripting;
using System.ComponentModel;
using System.Reactive.Disposables;
using NullByte.Presentation.Startup;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Classic.ViewModels;
using NullByte.Presentation.Interfaces.Enhanced.Editor;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IDispatcher dispatcher;
    private readonly CompositeDisposable subscriptions = [];

    public MainWindowViewModel(StartupViewModel startup, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(startup);
        ArgumentNullException.ThrowIfNull(dispatcher);
        Startup = startup;
        this.dispatcher = dispatcher;
        Startup.PropertyChanged += OnStartupPropertyChanged;
    }

    public StartupViewModel Startup { get; }

    [ObservableProperty]
    public partial StatusBarViewModel? Status { get; set; }

    [ObservableProperty]
    public partial OperationsViewModel? Operations { get; set; }

    [ObservableProperty]
    public partial ActivityPresenter? Activity { get; set; }

    [ObservableProperty]
    public partial TerminalViewModel? Terminal { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ToggleDebugPanelCommand))]
    public partial DebugViewModel? Debug { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsClassicShell))]
    [NotifyPropertyChangedFor(nameof(IsEnhancedShell))]
    public partial InterfaceKind ActiveInterface { get; set; } = InterfaceKind.Classic;

    [ObservableProperty]
    public partial EnhancedShellViewModel? Enhanced { get; set; }

    public bool IsClassicShell => ActiveInterface == InterfaceKind.Classic;

    public bool IsEnhancedShell => ActiveInterface == InterfaceKind.Enhanced;

    public IInterfaceSelection? InterfaceSelection { get; private set; }

    public void AttachGame(
        IGame game,
        ITerminal terminal,
        TerminalCommandCatalog catalog,
        ISaveGameService? saveService = null,
        IInterfaceSelection? interfaceSelection = null,
        ISettingsService? settings = null,
        string? startupNotice = null,
        INewGameService? newGames = null,
        ScriptRuntime? scripts = null,
        IDialogService? dialogService = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(catalog);

        if (Terminal is not null)
            throw new InvalidOperationException("A game is already attached.");

        Status = new StatusBarViewModel(game, dispatcher);
        subscriptions.Add(Status);
        Operations = new OperationsViewModel(game, dispatcher);
        subscriptions.Add(Operations);
        var activity = new ActivityPresenter(game, dispatcher);
        Activity = activity;
        activity.PropertyChanged += OnActivityPropertyChanged;
        subscriptions.Add(activity);
        Terminal = new TerminalViewModel(
            game,
            terminal,
            dispatcher,
            catalog,
            new TerminalCompletionContext(game, saveService),
            newGames)
        {
            IsBlocked = activity.IsBlocking
        };
        if (!string.IsNullOrWhiteSpace(startupNotice))
            Terminal.Lines.Add(new TerminalEntry(startupNotice, TerminalEntryKind.System));
        subscriptions.Add(Terminal);
        Debug = new DebugViewModel(game, dispatcher);
        subscriptions.Add(Debug);

        if (interfaceSelection is not null)
        {
            InterfaceSelection = interfaceSelection;
            interfaceSelection.Changed += OnInterfaceSelectionChanged;
            ActiveInterface = interfaceSelection.EffectiveInterface;
            EditorScriptService? editorScripts = null;
            if (scripts is not null)
            {
                editorScripts = new EditorScriptService(scripts);
                subscriptions.Add(editorScripts);
            }

            Enhanced = new EnhancedShellViewModel(
                game,
                Terminal,
                activity,
                interfaceSelection,
                saveService,
                dispatcher,
                settings,
                newGames,
                editorScripts,
                dialogService);
            subscriptions.Add(Enhanced);
        }
    }

    public async Task OpenInEditorAsync(string path)
    {
        if (Enhanced is null)
            return;
        await Enhanced.OpenEditorPathAsync(path);
    }

    public async Task<bool> ConfirmEditorCloseAsync()
    {
        if (Enhanced is null)
            return true;
        return await Enhanced.ConfirmEditorCloseAsync();
    }

    public void Dispose()
    {
        Startup.PropertyChanged -= OnStartupPropertyChanged;
        if (InterfaceSelection is not null)
            InterfaceSelection.Changed -= OnInterfaceSelectionChanged;
        if (Activity is not null)
            Activity.PropertyChanged -= OnActivityPropertyChanged;
        subscriptions.Dispose();
    }

    private bool CanToggleDebugPanel() => Debug is not null && !Startup.IsOverlayVisible;

    [RelayCommand(CanExecute = nameof(CanToggleDebugPanel))]
    private void ToggleDebugPanel()
    {
        if (!CanToggleDebugPanel())
            return;
        Debug!.TogglePanelCommand.Execute(null);
    }

    private void OnStartupPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(StartupViewModel.IsOverlayVisible))
            return;

        if (Startup.IsOverlayVisible && Debug?.IsPanelVisible == true)
            Debug.IsPanelVisible = false;
        ToggleDebugPanelCommand.NotifyCanExecuteChanged();
    }

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ActivityPresenter.IsBlocking))
            return;
        if (Terminal is not null)
            Terminal.IsBlocked = Activity?.IsBlocking == true;
    }

    private void OnInterfaceSelectionChanged() =>
        ActiveInterface = InterfaceSelection?.EffectiveInterface ?? InterfaceKind.Classic;
}
