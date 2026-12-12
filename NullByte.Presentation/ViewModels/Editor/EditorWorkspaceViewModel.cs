using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Settings;
using NullByte.ViewModels.Workspace;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Editor;

public enum EditorSearchAction
{
    FindNext,
    FindPrevious,
    ReplaceCurrent,
    ReplaceAll,
}

public sealed record EditorBreadcrumbItem(string Label, string? DirectoryPath);

/// <summary>
/// Root view model of the full-window editor page (spec: EDITOR_SPECIFICATION.md).
/// Owns the open documents, the Explorer, save/save-as flow and navigation.
/// Singleton for the application lifetime; <see cref="ShellViewModel"/> must not
/// dispose it on navigate-away — the DI container owns its disposal.
/// </summary>
public partial class EditorWorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly IUserDialogService dialogs;
    private readonly IGameSession session;
    private readonly INavigationService navigation;
    private readonly TerminalViewModel terminal;
    private readonly CompositeDisposable subscriptions = [];
    private readonly Dispatcher dispatcher;
    private IDisposable? gameEventSubscription;
    private EditorDocumentViewModel? saveAsDocument;
    private EditorDocumentViewModel? subscribedDocument;
    private int isDisposed;

    public EditorWorkspaceViewModel(
        IUserDialogService dialogs,
        IGameSession session,
        INavigationService navigation,
        TerminalViewModel terminal,
        DebugViewModel debug)
    {
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        this.navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        this.terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
        Debug = debug ?? throw new ArgumentNullException(nameof(debug));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        Explorer = new ExplorerViewModel(session);
        Explorer.FileSelected += OnExplorerFileSelected;
        terminal.EditorOpenRequested += OnEditorOpenRequested;
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
    }

    public ExplorerViewModel Explorer { get; }

    public DebugViewModel Debug { get; }

    public ObservableCollection<EditorDocumentViewModel> Documents { get; } = [];

    public ObservableCollection<EditorBreadcrumbItem> Breadcrumbs { get; } = [];

    [ObservableProperty]
    public partial EditorDocumentViewModel? ActiveDocument { get; set; }

    [ObservableProperty]
    public partial string CurrentServerName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ActiveFileName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ActiveSizeDisplay { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ActiveModifiedDisplay { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ActivePathDisplay { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ActiveServerDisplay { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SaveStateText { get; private set; } = "No file open";

    [ObservableProperty]
    public partial string CaretText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string LanguageText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsSaveAsVisible { get; private set; }

    [ObservableProperty]
    public partial string SaveAsPath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FindText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReplaceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool MatchCase { get; set; }

    [ObservableProperty]
    public partial string SearchStatus { get; private set; } = string.Empty;

    public bool HasActiveDocument => ActiveDocument is not null;

    public bool CanSearch => !string.IsNullOrEmpty(FindText);

    public bool HasUnsavedDocuments => Documents.Any(document => document.IsDirty);

    public event Action? UndoRequested;

    public event Action? RedoRequested;

    public event Action<EditorSearchAction>? SearchRequested;

    /// <summary>Called when the page becomes visible: refresh server identity and Explorer.</summary>
    public async Task ActivateAsync()
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        await RefreshServerInfoAsync();
        if (Explorer.Root is null)
            await Explorer.LoadRootAsync();
        else
            await Explorer.RefreshAsync();
    }

    /// <summary>
    /// Guarded application close (spec §5.4): asks before losing dirty buffers.
    /// Returns true when the application may close.
    /// </summary>
    public async Task<bool> ConfirmCloseAsync()
    {
        var dirty = Documents.Where(document => document.IsDirty).ToList();
        if (dirty.Count == 0)
            return true;

        var names = string.Join(", ", dirty.Select(document => document.FileName));
        return await dialogs.ConfirmAsync(
            "Close NullByte?",
            $"{dirty.Count} document(s) have unsaved changes ({names}) and will be lost. Close anyway?");
    }

    /// <summary>Opens (or activates) the tab for a virtual file path.</summary>
    public async Task<bool> OpenFileAsync(string path, bool createIfMissing = false)
    {
        if (session is null || string.IsNullOrWhiteSpace(path))
            return false;

        // Fast path for already-canonical paths (Explorer, terminal edit with '/').
        string? canonical = path.StartsWith('/') ? path[1..] : null;
        if (canonical is not null)
        {
            var existing = FindOpenDocument(canonical);
            if (existing is not null)
            {
                ActiveDocument = existing;
                return true;
            }
        }

        var document = new EditorDocumentViewModel(dialogs, session);
        if (!await document.OpenAsync(path, createIfMissing))
            return false;

        // The open may have canonicalised differently than the fast path guessed;
        // never keep two tabs for one file.
        var duplicate = FindOpenDocument(document.Path);
        if (duplicate is not null)
        {
            ActiveDocument = duplicate;
            return true;
        }

        Documents.Add(document);
        ActiveDocument = document;
        return true;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
            return;

        terminal.EditorOpenRequested -= OnEditorOpenRequested;
        session.Changed -= OnSessionChanged;
        if (subscribedDocument is not null)
            subscribedDocument.PropertyChanged -= OnActiveDocumentPropertyChanged;
        Explorer.FileSelected -= OnExplorerFileSelected;
        gameEventSubscription?.Dispose();
        subscriptions.Dispose();
    }

    [RelayCommand]
    private void NewDocument()
    {
        var count = Documents.Count(document => document.Path.Length == 0);
        var name = count == 0 ? "Untitled" : $"Untitled-{count}";
        var document = EditorDocumentViewModel.CreateUntitled(dialogs, session, name);
        Documents.Add(document);
        ActiveDocument = document;
    }

    [RelayCommand(CanExecute = nameof(HasActiveDocument))]
    private async Task SaveActiveAsync()
    {
        if (ActiveDocument is not { } document)
            return;

        var outcome = await document.SaveAsync();
        if (outcome == EditorSaveOutcome.NeedsSaveAs)
        {
            await ShowSaveAsBarAsync(document);
            return;
        }

        if (outcome == EditorSaveOutcome.Saved)
            await Explorer.RefreshAsync();
    }

    [RelayCommand]
    private async Task ConfirmSaveAsAsync()
    {
        if (saveAsDocument is not { } document || string.IsNullOrWhiteSpace(SaveAsPath))
            return;

        var outcome = await document.SaveAsync(SaveAsPath.Trim());
        if (outcome == EditorSaveOutcome.Saved)
        {
            IsSaveAsVisible = false;
            saveAsDocument = null;
            await Explorer.RefreshAsync();
            RefreshActiveProjections();
        }
    }

    [RelayCommand]
    private void CancelSaveAs()
    {
        IsSaveAsVisible = false;
        saveAsDocument = null;
    }

    [RelayCommand]
    private async Task CloseDocumentAsync(EditorDocumentViewModel? document)
    {
        if (document is null || !Documents.Contains(document))
            return;

        if (document.IsDirty
            && !await dialogs.ConfirmAsync(
                "Unsaved changes",
                $"Close '{document.FileName}'? Its unsaved changes will be lost."))
            return;

        var index = Documents.IndexOf(document);
        var wasActive = ReferenceEquals(ActiveDocument, document);
        Documents.Remove(document);
        if (wasActive)
        {
            ActiveDocument = Documents.Count == 0
                ? null
                : Documents[Math.Min(index, Documents.Count - 1)];
        }
    }

    [RelayCommand(CanExecute = nameof(HasActiveDocument))]
    private Task CloseActiveDocumentAsync() => CloseDocumentAsync(ActiveDocument);

    [RelayCommand]
    private async Task ExpandBreadcrumbAsync(EditorBreadcrumbItem? item)
    {
        if (item?.DirectoryPath is not { } path)
            return;
        await Explorer.ExpandToPathAsync(path);
    }

    [RelayCommand]
    private Task RefreshExplorerAsync() => Explorer.RefreshAsync();

    [RelayCommand]
    private void BackToWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    [RelayCommand]
    private void OpenSettings() => navigation.NavigateTo<SettingsViewModel>();

    [RelayCommand]
    private async Task ShowHelpAsync() => await dialogs.ShowInformationAsync(
        "Editor shortcuts",
        "Ctrl+S — Save file\n" +
        "Ctrl+F — Find\n" +
        "Ctrl+H — Find and replace\n" +
        "Ctrl+W — Close tab\n" +
        "Ctrl+Z / Ctrl+Y — Undo / redo\n\n" +
        "Only .cs files are scripts: they can be measured for RAM and run.\n" +
        "Plain files such as .txt are edited the same way but never compiled.");

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void FindNext() => SearchRequested?.Invoke(EditorSearchAction.FindNext);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void FindPrevious() => SearchRequested?.Invoke(EditorSearchAction.FindPrevious);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void ReplaceCurrent() => SearchRequested?.Invoke(EditorSearchAction.ReplaceCurrent);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void ReplaceAll() => SearchRequested?.Invoke(EditorSearchAction.ReplaceAll);

    [RelayCommand]
    private void Undo() => UndoRequested?.Invoke();

    [RelayCommand]
    private void Redo() => RedoRequested?.Invoke();

    public void SetSearchStatus(string status) => SearchStatus = status;

    partial void OnActiveDocumentChanged(EditorDocumentViewModel? value)
    {
        OnPropertyChanged(nameof(HasActiveDocument));
        SaveActiveCommand.NotifyCanExecuteChanged();
        CloseActiveDocumentCommand.NotifyCanExecuteChanged();
        IsSaveAsVisible = false;
        saveAsDocument = null;
        RefreshActiveProjections();
    }

    partial void OnFindTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanSearch));
        FindNextCommand.NotifyCanExecuteChanged();
        FindPreviousCommand.NotifyCanExecuteChanged();
        ReplaceCurrentCommand.NotifyCanExecuteChanged();
        ReplaceAllCommand.NotifyCanExecuteChanged();
    }

    private EditorDocumentViewModel? FindOpenDocument(string canonicalPath) =>
        Documents.FirstOrDefault(document =>
            ReferenceEquals(document.OriginGame, session.Current)
            && string.Equals(document.Path, canonicalPath, StringComparison.Ordinal));

    private async Task ShowSaveAsBarAsync(EditorDocumentViewModel document)
    {
        saveAsDocument = document;
        var suggestion = document.Path.Length > 0 ? document.Path : string.Empty;
        try
        {
            var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
            if (suggestion.Length == 0)
                suggestion = profile.CurrentDirectory.Length == 0
                    ? "untitled.txt"
                    : profile.CurrentDirectory + "/untitled.txt";
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            suggestion = "untitled.txt";
        }

        SaveAsPath = suggestion;
        IsSaveAsVisible = true;
    }

    private async Task RefreshServerInfoAsync()
    {
        try
        {
            var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
            ServerDetailsView? server = profile.CurrentServerId is { } serverId
                ? await session.Queries.QueryAsync(new GetServerDetailsQuery(serverId))
                : null;
            CurrentServerName = server?.Hostname ?? string.Empty;
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            CurrentServerName = string.Empty;
        }

        RebuildBreadcrumbs();
    }

    private void RebuildBreadcrumbs()
    {
        Breadcrumbs.Clear();
        var host = CurrentServerName.Length > 0 ? CurrentServerName : "server";
        Breadcrumbs.Add(new EditorBreadcrumbItem(host, string.Empty));
        if (ActiveDocument is not { } document || document.Path.Length == 0)
            return;

        var segments = document.Path.Split('/');
        var cumulative = string.Empty;
        for (var i = 0; i < segments.Length - 1; i++)
        {
            cumulative = cumulative.Length == 0 ? segments[i] : cumulative + "/" + segments[i];
            Breadcrumbs.Add(new EditorBreadcrumbItem(segments[i], cumulative));
        }

        var parent = segments.Length > 1 ? string.Join("/", segments[..^1]) : string.Empty;
        Breadcrumbs.Add(new EditorBreadcrumbItem(segments[^1], parent));
    }

    private void RefreshActiveProjections()
    {
        if (!ReferenceEquals(subscribedDocument, ActiveDocument))
        {
            if (subscribedDocument is not null)
                subscribedDocument.PropertyChanged -= OnActiveDocumentPropertyChanged;
            subscribedDocument = ActiveDocument;
            if (subscribedDocument is not null)
                subscribedDocument.PropertyChanged += OnActiveDocumentPropertyChanged;
        }

        if (ActiveDocument is not { } document)
        {
            ActiveFileName = string.Empty;
            ActiveSizeDisplay = string.Empty;
            ActiveModifiedDisplay = string.Empty;
            ActivePathDisplay = string.Empty;
            ActiveServerDisplay = string.Empty;
            SaveStateText = "No file open";
            CaretText = string.Empty;
            LanguageText = string.Empty;
            RebuildBreadcrumbs();
            return;
        }

        ActiveFileName = document.FileName;
        ActiveSizeDisplay = document.SizeDisplay;
        ActiveModifiedDisplay = document.ModifiedText;
        ActivePathDisplay = document.DisplayPath;
        ActiveServerDisplay = document.Hostname.Length > 0 ? document.Hostname : CurrentServerName;
        SaveStateText = document.IsDirty
            ? "● Unsaved changes"
            : document.Path.Length > 0 ? $"✓ Saved: {document.FileName}" : "New document";
        CaretText = $"Ln {document.CaretLine}, Col {document.CaretColumn}";
        LanguageText = document.LanguageName;
        OnPropertyChanged(nameof(HasUnsavedDocuments));
        RebuildBreadcrumbs();
    }

    private void OnActiveDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(EditorDocumentViewModel.Text):
            case nameof(EditorDocumentViewModel.IsDirty):
            case nameof(EditorDocumentViewModel.Path):
            case nameof(EditorDocumentViewModel.DocumentName):
            case nameof(EditorDocumentViewModel.ModifiedText):
            case nameof(EditorDocumentViewModel.CaretLine):
            case nameof(EditorDocumentViewModel.CaretColumn):
                RefreshActiveProjections();
                break;
        }
    }

    private void OnExplorerFileSelected(string canonicalPath) =>
        _ = OpenFileAsync("/" + canonicalPath);

    private void OnEditorOpenRequested(string path)
    {
        _ = OpenAndNavigateAsync(path);
    }

    private async Task OpenAndNavigateAsync(string path)
    {
        try
        {
            if (await OpenFileAsync(path, createIfMissing: true))
                navigation.NavigateTo<EditorWorkspaceViewModel>();
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Could not open editor file '{0}': {1}", path, exception);
        }
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        if (dispatcher.CheckAccess())
        {
            SubscribeToGame(game);
            _ = RefreshAfterSessionChangeAsync();
        }
        else
        {
            dispatcher.BeginInvoke(new Action(() =>
            {
                if (Volatile.Read(ref isDisposed) == 0 && ReferenceEquals(session.Current, game))
                {
                    SubscribeToGame(game);
                    _ = RefreshAfterSessionChangeAsync();
                }
            }));
        }
    }

    private async Task RefreshAfterSessionChangeAsync()
    {
        await RefreshServerInfoAsync();
        await Explorer.LoadRootAsync();
    }

    private void SubscribeToGame(IGame game)
    {
        gameEventSubscription?.Dispose();
        gameEventSubscription = null;
        if (game.Events is null)
            return;

        gameEventSubscription = game.Events
            .OfType<PlayerLocationChangedEvent>()
            .Subscribe(
                location =>
                {
                    if (dispatcher.CheckAccess())
                        _ = RefreshAfterLocationChangeAsync();
                    else
                        dispatcher.BeginInvoke(new Action(() => _ = RefreshAfterLocationChangeAsync()));
                },
                error => System.Diagnostics.Trace.TraceError("Editor game-event stream failed: {0}", error));
        subscriptions.Add(gameEventSubscription);
    }

    private async Task RefreshAfterLocationChangeAsync()
    {
        await RefreshServerInfoAsync();
        await Explorer.LoadRootAsync();
    }
}
