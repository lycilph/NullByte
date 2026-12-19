using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Presentation.Navigation;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Settings;
using NullByte.ViewModels.Workspace;
using NullByte.ViewModels.Shell;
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

public enum EditorBottomTab
{
    Problems,
    Output,
}

/// <summary>
/// Root view model of the full-window editor page (spec: EDITOR_SPECIFICATION.md).
/// Owns the open documents, the Explorer, save/save-as flow and navigation.
/// Singleton for the application lifetime; <see cref="ShellViewModel"/> must not
/// dispose it on navigate-away — the DI container owns its disposal.
/// </summary>
public partial class EditorWorkspaceViewModel : ObservableObject, IDisposable, IDebugPanelHost
{
    private readonly IUserDialogService dialogs;
    private readonly IGameSession session;
    private readonly INavigationService navigation;
    private readonly TerminalViewModel terminal;
    private readonly IScriptLauncher launcher;
    private readonly IScriptLanguageService languageService;
    private readonly IScriptSourceSnapshotProvider sourceSnapshotProvider;
    private readonly CompositeDisposable subscriptions = [];
    private readonly Dictionary<string, HashSet<int>> runningByKey = [];
    private double? runServerTotalGb;
    private double runServerUsedGb;
    private int ramRefreshVersion;
    private readonly Dispatcher dispatcher;
    private CancellationTokenSource? ramMeasurementDebounce;
    private IDisposable? gameEventSubscription;
    private IDisposable? fileEventSubscription;
    private Guid? currentServerId;
    private EditorDocumentViewModel? saveAsDocument;
    private EditorDocumentViewModel? subscribedDocument;
    private int isDisposed;

    public EditorWorkspaceViewModel(
        IUserDialogService dialogs,
        IGameSession session,
        INavigationService navigation,
        TerminalViewModel terminal,
        IScriptLauncher launcher,
        IScriptLanguageService languageService,
        IScriptSourceSnapshotProvider sourceSnapshotProvider)
    {
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        this.navigation = navigation ?? throw new ArgumentNullException(nameof(navigation));
        this.terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
        this.launcher = launcher ?? throw new ArgumentNullException(nameof(launcher));
        this.languageService = languageService ?? throw new ArgumentNullException(nameof(languageService));
        this.sourceSnapshotProvider = sourceSnapshotProvider ?? throw new ArgumentNullException(nameof(sourceSnapshotProvider));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        Explorer = new ExplorerViewModel(session);
        Explorer.FileSelected += OnExplorerFileSelected;
        terminal.EditorOpenRequested += OnEditorOpenRequested;
        session.Changed += OnSessionChanged;
        launcher.ProcessStarted += OnProcessStarted;
        launcher.ProcessCompleted += OnProcessCompleted;
        launcher.ProcessFailed += OnProcessFailed;
        launcher.ProcessKilled += OnProcessKilled;
        launcher.ProcessTerminated += OnProcessTerminated;
        SubscribeToGame(session.Current);
    }

    public ExplorerViewModel Explorer { get; }

    public ObservableCollection<EditorDocumentViewModel> Documents { get; } = [];

    public ObservableCollection<EditorBreadcrumbItem> Breadcrumbs { get; } = [];

    /// <summary>Editor-scoped run/save log (spec §8.4). Script Print output lives in the Workspace terminal instead.</summary>
    public ObservableCollection<string> OutputLines { get; } = [];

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

    [ObservableProperty]
    public partial string RamUsageText { get; private set; } = "—";

    [ObservableProperty]
    public partial string RamPercentText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial double ServerRamPercent { get; private set; }

    [ObservableProperty]
    public partial string RamPillText { get; private set; } = "RAM: —";

    [ObservableProperty]
    public partial string RamPillTooltip { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string ScriptMemoryDisplay { get; private set; } = "—";

    [ObservableProperty]
    public partial string ScriptMemoryTooltip { get; private set; } = "Not a script";

    [ObservableProperty]
    public partial bool IsActiveScriptRunning { get; private set; }

    [ObservableProperty]
    public partial bool IsRunRamExceeded { get; private set; }

    [ObservableProperty]
    public partial string RunStopText { get; private set; } = "Run Script";

    [ObservableProperty]
    public partial string RunToolTipText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsActiveScriptDocument { get; private set; }

    [ObservableProperty]
    public partial int ProblemsCount { get; private set; }

    [ObservableProperty]
    public partial EditorBottomTab SelectedBottomTab { get; set; } = EditorBottomTab.Problems;

    [ObservableProperty]
    public partial bool IsBottomPanelCollapsed { get; set; }

    [ObservableProperty]
    public partial double BottomPanelHeight { get; set; } = 130;

    public bool HasActiveDocument => ActiveDocument is not null;

    public bool CanSearch => !string.IsNullOrEmpty(FindText);

    public bool HasUnsavedDocuments => Documents.Any(document => document.IsDirty);

    public event Action? NavigationRequested;

    public event Action? ReturnRequested;

    public event Action? UndoRequested;

    public event Action? RedoRequested;

    public event Action<EditorSearchAction>? SearchRequested;

    /// <summary>Raised when a Problems entry asks the editor surface to move the caret (line, column; 1-based).</summary>
    public event Action<int, int>? GotoLineRequested;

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
        await RefreshRamAsync();
    }

    /// <summary>Appends one line to the editor Output log (spec §8.4).</summary>
    public void AppendOutput(string line) => OutputLines.Add(line);

    /// <summary>
    /// Requests completion for one exact editor buffer. Included sources are
    /// captured from the document's origin server, with other open buffers taking
    /// precedence over disk contents.
    /// </summary>
    public bool IsCompletionContextCurrent(EditorDocumentViewModel document) =>
        ReferenceEquals(document.OriginGame, session.Current);

    public async Task<ScriptCompletionResult> GetCompletionsAsync(
        EditorDocumentViewModel document,
        int caretOffset,
        ScriptCompletionTriggerKind triggerKind,
        char? triggerCharacter,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        var documentId = document.LanguageDocumentId;
        var version = document.TextVersion;
        var sourceText = document.Text;
        var fileName = document.Path;
        var offset = Math.Clamp(caretOffset, 0, sourceText.Length);

        if (!Documents.Contains(document)
            || !document.IsScript
            || document.OriginServerGuid is not { } originServerId
            || !ReferenceEquals(document.OriginGame, session.Current))
        {
            return new ScriptCompletionResult(documentId, version, offset, []);
        }

        var openDocuments = Documents
            .Where(other => !ReferenceEquals(other, document)
                && other.IsScript
                && other.OriginServerGuid == originServerId)
            .Select(other => new ScriptSourceFile(other.Path, other.Text))
            .ToArray();

        var includedFiles = await sourceSnapshotProvider.GetIncludedSourcesAsync(
            originServerId,
            fileName,
            sourceText,
            openDocuments,
            cancellationToken).ConfigureAwait(false);

        var request = new ScriptLanguageRequest(
            documentId,
            fileName,
            sourceText,
            offset,
            version,
            includedFiles)
        {
            TriggerKind = triggerKind,
            TriggerCharacter = triggerCharacter,
        };

        return await languageService.GetCompletionsAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptHoverResult?> GetHoverAsync(
        EditorDocumentViewModel document,
        int caretOffset,
        CancellationToken cancellationToken = default)
    {
        var request = await CreateLanguageRequestAsync(document, caretOffset, cancellationToken).ConfigureAwait(false);
        return request is null
            ? null
            : await languageService.GetHoverAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
        EditorDocumentViewModel document,
        int caretOffset,
        CancellationToken cancellationToken = default)
    {
        var request = await CreateLanguageRequestAsync(document, caretOffset, cancellationToken).ConfigureAwait(false);
        return request is null
            ? null
            : await languageService.GetSignatureHelpAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptDefinitionResult?> GetDefinitionAsync(
        EditorDocumentViewModel document,
        int caretOffset,
        CancellationToken cancellationToken = default)
    {
        var request = await CreateLanguageRequestAsync(document, caretOffset, cancellationToken).ConfigureAwait(false);
        return request is null
            ? null
            : await languageService.GetDefinitionAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ScriptLanguageRequest?> CreateLanguageRequestAsync(
        EditorDocumentViewModel document,
        int caretOffset,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(document);
        var documentId = document.LanguageDocumentId;
        var version = document.TextVersion;
        var sourceText = document.Text;
        var fileName = document.Path;
        var offset = Math.Clamp(caretOffset, 0, sourceText.Length);
        if (!Documents.Contains(document)
            || !document.IsScript
            || document.OriginServerGuid is not { } originServerId
            || !ReferenceEquals(document.OriginGame, session.Current))
            return null;

        var openDocuments = Documents
            .Where(other => !ReferenceEquals(other, document)
                && other.IsScript
                && other.OriginServerGuid == originServerId)
            .Select(other => new ScriptSourceFile(other.Path, other.Text))
            .ToArray();
        var includedFiles = await sourceSnapshotProvider.GetIncludedSourcesAsync(
            originServerId, fileName, sourceText, openDocuments, cancellationToken).ConfigureAwait(false);

        if (!Documents.Contains(document)
            || document.TextVersion != version
            || !ReferenceEquals(document.OriginGame, session.Current))
            return null;

        return new ScriptLanguageRequest(
            documentId, fileName, sourceText, offset, version, includedFiles);
    }

    /// <summary>Adjusts the bottom-panel height from a splitter drag (delta in pixels, clamped).</summary>
    public void AdjustBottomPanelHeight(double delta)
    {
        BottomPanelHeight = Math.Clamp(BottomPanelHeight - delta, 80, 450);
    }

    /// <summary>
    /// Refreshes server RAM usage and, for a script document, its measured script RAM
    /// and per-document Problems. Plain documents never touch the launcher (spec §7.7).
    /// </summary>
    public async Task RefreshRamAsync(bool measureScript = true)
    {
        var version = measureScript ? Interlocked.Increment(ref ramRefreshVersion) : Volatile.Read(ref ramRefreshVersion);
        var document = ActiveDocument;
        try
        {
            var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
            ServerDetailsView? server = profile.CurrentServerId is { } serverId
                ? await session.Queries.QueryAsync(new GetServerDetailsQuery(serverId))
                : null;
            if (Volatile.Read(ref isDisposed) != 0 || version != ramRefreshVersion)
                return;

            var total = server?.RamGb ?? 0;
            var used = profile.CurrentServerId is { } currentId ? launcher.GetUsedRam(currentId) : 0;

            // Availability for the Run gate is about the document's own server.
            runServerTotalGb = null;
            runServerUsedGb = 0;
            if (document?.OriginServerGuid is { } docServerId && docServerId == profile.CurrentServerId)
            {
                runServerTotalGb = server?.RamGb;
                runServerUsedGb = used;
            }
            else if (document?.OriginServerGuid is { } otherServerId)
            {
                var docServer = await session.Queries.QueryAsync(new GetServerDetailsQuery(otherServerId));
                if (Volatile.Read(ref isDisposed) != 0 || version != ramRefreshVersion)
                    return;
                runServerTotalGb = docServer?.RamGb;
                runServerUsedGb = launcher.GetUsedRam(otherServerId);
            }

            var hostname = server?.Hostname ?? string.Empty;
            var processes = hostname.Length > 0 ? launcher.ProcessesRunning(hostname) : [];
            UpdateServerRamDisplay(used, total, hostname, processes);
            SyncRunningState();

            if (!measureScript)
                return;

            if (document is null || !document.IsScript)
            {
                UpdateScriptMemoryDisplay(document);
                RefreshActiveProjections();
                return;
            }

            if (version != ramRefreshVersion || !ReferenceEquals(ActiveDocument, document))
                return;

            if (!ReferenceEquals(document.OriginGame, session.Current))
            {
                document.SetRamMeasurement(new EditorRamMeasurement(
                    null,
                    [],
                    "This document belongs to a previous game session. Save it into the current game before measuring RAM."));
                document.SetDiagnostics([]);
                document.SetRamDiagnostics([]);
                UpdateScriptMemoryDisplay(document);
                RefreshActiveProjections();
                return;
            }

            var sourceText = document.Text;
            var measured = await launcher.MeasureRamAsync(document.Hostname, document.Path, sourceText);
            if (Volatile.Read(ref isDisposed) != 0 || version != ramRefreshVersion
                || !ReferenceEquals(ActiveDocument, document))
                return;

            if (measured.Succeeded)
            {
                document.SetRamMeasurement(new EditorRamMeasurement(
                    measured.RamCost,
                    measured.Breakdown,
                    null));
                document.SetRamDiagnostics(measured.Diagnostics);
            }
            else
            {
                var failureMessage = measured.FailureMessage ?? "Could not measure this script.";
                if (!string.Equals(document.RamMeasurement?.FailureMessage, failureMessage, StringComparison.Ordinal))
                    AppendOutput($"RAM measurement failed for {document.Path}: {failureMessage}");
                document.SetRamMeasurement(new EditorRamMeasurement(null, [], failureMessage));
                document.SetRamDiagnostics(measured.Diagnostics);
            }

            UpdateScriptMemoryDisplay(document);
            RefreshActiveProjections();
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Editor RAM refresh failed: {0}", exception);
        }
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

    /// <summary>
    /// Opens (or activates) the tab for a virtual file path on the connected server.
    /// The document keeps that server as its origin for later saves (spec §11.3).
    /// </summary>
    public async Task<bool> OpenFileAsync(string path, bool createIfMissing = false, Guid? targetServerId = null)
    {
        if (session is null || string.IsNullOrWhiteSpace(path))
            return false;

        // Fast path for already-canonical paths (Explorer, terminal edit with '/').
        string? canonical = path.StartsWith('/') ? path[1..] : null;
        if (canonical is not null)
        {
            var existing = FindOpenDocument(canonical, targetServerId ?? currentServerId);
            if (existing is not null)
            {
                ActiveDocument = existing;
                return true;
            }
        }

        var document = new EditorDocumentViewModel(dialogs, session);
        if (!await document.OpenAsync(path, createIfMissing, targetServerId))
            return false;

        // The open may have canonicalised differently than the fast path guessed;
        // never keep two tabs for one file.
        var duplicate = FindOpenDocument(document.Path, document.OriginServerGuid);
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
        launcher.ProcessStarted -= OnProcessStarted;
        launcher.ProcessCompleted -= OnProcessCompleted;
        launcher.ProcessFailed -= OnProcessFailed;
        launcher.ProcessKilled -= OnProcessKilled;
        launcher.ProcessTerminated -= OnProcessTerminated;
        CancelPendingBufferMeasurement();
        if (subscribedDocument is not null)
        {
            subscribedDocument.PropertyChanged -= OnActiveDocumentPropertyChanged;
            subscribedDocument.Diagnostics.CollectionChanged -= OnActiveDiagnosticsChanged;
        }
        Explorer.FileSelected -= OnExplorerFileSelected;
        gameEventSubscription?.Dispose();
        fileEventSubscription?.Dispose();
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
        {
            await Explorer.RefreshAsync();
            await RefreshRamAsync();
        }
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
            await RefreshRamAsync();
        }
    }

    [RelayCommand]
    private void CancelSaveAs()
    {
        IsSaveAsVisible = false;
        saveAsDocument = null;
    }

    /// <summary>Save-then-run for script documents (spec §10); stops the process this tab launched when running.</summary>
    [RelayCommand(CanExecute = nameof(CanRunOrStop))]
    private async Task RunOrStopAsync()
    {
        if (ActiveDocument is not { } document || !document.IsScript)
            return;

        var key = RunningKey(document.Hostname, document.Path);
        if (runningByKey.TryGetValue(key, out var pids) && pids.Count > 0)
        {
            foreach (var pid in pids.ToList())
            {
                launcher.Kill(pid);
                AppendOutput($"Killing process {pid} ({document.Path})...");
            }
            SyncRunningState();
            return;
        }

        if (!ReferenceEquals(document.OriginGame, session.Current))
        {
            await ShowSaveAsBarAsync(document);
            return;
        }

        if (document.IsDirty)
        {
            var outcome = await document.SaveAsync();
            if (outcome == EditorSaveOutcome.NeedsSaveAs)
            {
                await ShowSaveAsBarAsync(document);
                return;
            }
            if (outcome == EditorSaveOutcome.Failed)
                return;
            await Explorer.RefreshAsync();
        }

        ScriptStartResult result;
        try
        {
            var scriptArgs = document.RunArgsText
                .Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            result = await launcher.StartAsync(
                document.Hostname, document.Path, scriptArgs, document.RunThreads);
        }
        catch (Exception exception)
        {
            AppendOutput($"Run failed: {exception.Message}");
            return;
        }

        document.SetDiagnostics(result.Diagnostics);
        ProblemsCount = document.Diagnostics.Count;
        if (result.Succeeded)
        {
            AppendOutput($"Running {document.Path} (PID {result.Pid}).");
            // Reconcile from the launcher instead of trusting the start result:
            // a fast script may already have completed (and fired Completed)
            // before StartAsync returned here.
            SyncRunningState();
        }
        else
        {
            AppendOutput(result.FailureMessage ?? $"Could not run '{document.Path}'.");
            SelectedBottomTab = EditorBottomTab.Problems;
            IsBottomPanelCollapsed = false;
        }

        RefreshActiveProjections();
        await RefreshRamAsync();
    }

    private bool CanRunOrStop()
    {
        if (ActiveDocument is not { IsScript: true, Path.Length: > 0 })
            return false;
        // Stopping a running script is always allowed; starting is blocked
        // when the required reservation exceeds the server's available RAM.
        return IsActiveScriptRunning
            || (ReferenceEquals(ActiveDocument.OriginGame, session.Current) && !IsRunRamExceeded);
    }

    [RelayCommand]
    private void ShowProblemsTab()
    {
        SelectedBottomTab = EditorBottomTab.Problems;
        IsBottomPanelCollapsed = false;
    }

    [RelayCommand]
    private void ShowOutputTab()
    {
        SelectedBottomTab = EditorBottomTab.Output;
        IsBottomPanelCollapsed = false;
    }

    [RelayCommand]
    private void ToggleBottomPanel() => IsBottomPanelCollapsed = !IsBottomPanelCollapsed;

    [RelayCommand]
    private void ClearOutput() => OutputLines.Clear();

    [RelayCommand]
    private void OpenDiagnostic(EditorDiagnosticViewModel? diagnostic)
    {
        if (diagnostic?.File is null || diagnostic.Line <= 0)
            return;

        var target = Documents.FirstOrDefault(d =>
            string.Equals(d.Path, diagnostic.File, StringComparison.Ordinal));
        if (target is not null)
            ActiveDocument = target;
        if (ActiveDocument is not null
            && string.Equals(ActiveDocument.Path, diagnostic.File, StringComparison.Ordinal))
        {
            GotoLineRequested?.Invoke(diagnostic.Line, diagnostic.Column);
        }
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
        // The Explorer only shows the connected server; breadcrumb expansion is
        // meaningless for a document that belongs to another server.
        if (ActiveDocument?.OriginServerGuid is { } originId && originId != currentServerId)
            return;
        await Explorer.ExpandToPathAsync(path);
    }

    [RelayCommand]
    private Task RefreshExplorerAsync() => Explorer.RefreshAsync();

    [RelayCommand]
    private void ReturnToPreviousPage() => ReturnRequested?.Invoke();

    [RelayCommand]
    private void OpenSettings() => navigation.NavigateTo<SettingsViewModel>();

    [RelayCommand]
    private async Task ShowHelpAsync() => await dialogs.ShowInformationAsync(
        "Editor shortcuts",
        "Ctrl+S — Save file\n" +
        "Ctrl+F — Find\n" +
        "Ctrl+H — Find and replace\n" +
        "Ctrl+W — Close tab\n" +
        "Ctrl+Z / Ctrl+Y — Undo / redo\n" +
        "Ctrl+B — Toggle the debug panel\n" +
        "Esc — Close the find panel\n\n" +
        "Only .cs and .cx files are scripts: they can be measured for RAM and run.\n" +
        "Plain files such as .txt are edited the same way but never compiled,\n" +
        "measured or run, and never show problems.\n\n" +
        "Run Script saves the file first, then launches it (1 thread).\n" +
        "Script Memory is measured from the saved file; RAM usage is what\n" +
        "running scripts reserve on the connected server (see `free`).\n\n" +
        "Problems shows the active file's last compile diagnostics —\n" +
        "double-click one to jump to its line. Script output (Print)\n" +
        "appears in the Workspace terminal; Output here logs editor actions.\n\n" +
        "Closing the app with unsaved tabs asks for confirmation first.");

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
        RunOrStopCommand.NotifyCanExecuteChanged();
        IsSaveAsVisible = false;
        saveAsDocument = null;
        CancelPendingBufferMeasurement();
        RefreshActiveProjections();
        _ = RefreshRamAsync();
    }

    partial void OnFindTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanSearch));
        FindNextCommand.NotifyCanExecuteChanged();
        FindPreviousCommand.NotifyCanExecuteChanged();
        ReplaceCurrentCommand.NotifyCanExecuteChanged();
        ReplaceAllCommand.NotifyCanExecuteChanged();
    }

    private void UpdateServerRamDisplay(
        double usedGb, double totalGb, string hostname, IReadOnlyList<ScriptProcessInfo> processes)
    {
        var percent = totalGb > 0 ? Math.Clamp(usedGb / totalGb * 100, 0, 100) : 0;
        ServerRamPercent = percent;
        RamUsageText = FormattableString.Invariant($"{usedGb:0.0} GB / {totalGb:0.0} GB");
        RamPercentText = FormattableString.Invariant($"{percent:0}%");
        RamPillText = FormattableString.Invariant($"RAM: {usedGb:0.0} / {totalGb:0.0} GB ({percent:0}%)");

        var lines = new List<string>
        {
            FormattableString.Invariant($"Used: {usedGb:N2} GB of {totalGb:N2} GB{(hostname.Length > 0 ? $" on {hostname}" : string.Empty)}"),
        };
        foreach (var process in processes.OrderBy(p => p.Filename, StringComparer.Ordinal))
        {
            lines.Add(FormattableString.Invariant(
                $"• {process.Filename} ({process.Threads} thread(s)) — {process.RamCost:N2} GB"));
        }
        if (processes.Count == 0)
            lines.Add("No scripts running.");
        lines.Add(FormattableString.Invariant($"Available: {Math.Max(0, totalGb - usedGb):N2} GB"));
        RamPillTooltip = string.Join("\n", lines);
    }

    private void UpdateScriptMemoryDisplay(EditorDocumentViewModel? document)
    {
        if (document is null || !document.IsScript)
        {
            ScriptMemoryDisplay = "—";
            ScriptMemoryTooltip = "Not a script";
            return;
        }

        var measurement = document.RamMeasurement;
        if (measurement?.RamCostGb is not { } perThread)
        {
            ScriptMemoryDisplay = "—";
            ScriptMemoryTooltip = measurement?.FailureMessage ?? "Measuring current editor buffer…";
            return;
        }

        var total = perThread * document.RunThreads;
        ScriptMemoryDisplay = FormattableString.Invariant($"{total:N2} GB");

        var lines = new List<string> { "Script RAM breakdown (current editor buffer):" };
        foreach (var component in measurement.Breakdown)
        {
            lines.Add(FormattableString.Invariant($"• {component.Label} — {component.CostGb:N2} GB"));
        }
        lines.Add(FormattableString.Invariant($"Per thread: {perThread:N2} GB"));
        lines.Add(FormattableString.Invariant($"× {document.RunThreads} thread(s) = {total:N2} GB"));
        ScriptMemoryTooltip = string.Join("\n", lines);
    }

    private double? RequiredRamGb(EditorDocumentViewModel document) =>
        document.IsScript && document.RamMeasurement?.RamCostGb is { } perThread
            ? perThread * document.RunThreads
            : null;

    private double? AvailableRamGb(EditorDocumentViewModel document) =>
        document.IsScript && runServerTotalGb is { } total
            ? Math.Max(0, total - runServerUsedGb)
            : null;

    private bool ComputeRunRamExceeded(EditorDocumentViewModel document) =>
        RequiredRamGb(document) is { } required
        && AvailableRamGb(document) is { } available
        && required > available;

    private static string RunningKey(string hostname, string path) => hostname + "|" + path;

    private bool IsRunning(EditorDocumentViewModel document) =>
        runningByKey.TryGetValue(RunningKey(document.Hostname, document.Path), out var pids)
        && pids.Count > 0;

    /// <summary>
    /// Rebuilds the tracked running set from the launcher's own process list
    /// (the source of truth), so fast completions, kills, session replacements
    /// and processes started elsewhere (terminal, restart-on-load) all converge
    /// to the actual state instead of trusting incremental events alone.
    /// </summary>
    private void SyncRunningState()
    {
        var hostnames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var document in Documents)
        {
            if (document.Hostname.Length > 0)
                hostnames.Add(document.Hostname);
        }
        foreach (var key in runningByKey.Keys)
            hostnames.Add(key.Split('|')[0]);

        runningByKey.Clear();
        foreach (var hostname in hostnames)
        {
            foreach (var process in launcher.ProcessesRunning(hostname))
            {
                var tracked = Documents.Any(document =>
                    string.Equals(document.Hostname, process.Hostname, StringComparison.Ordinal)
                    && string.Equals(document.Path, process.Filename, StringComparison.Ordinal));
                if (!tracked)
                    continue;
                var key = RunningKey(process.Hostname, process.Filename);
                if (!runningByKey.TryGetValue(key, out var pids))
                    runningByKey[key] = pids = [];
                pids.Add(process.Pid);
            }
        }

        RefreshActiveProjections();
    }

    private void OnProcessStarted(ScriptProcessInfo info)
    {
        RunOnDispatcher(() =>
        {
            SyncRunningState();
            _ = RefreshRamAsync(measureScript: false);
        });
    }

    private void OnProcessCompleted(ScriptProcessInfo info)
    {
        RunOnDispatcher(() =>
        {
            SyncRunningState();
            _ = RefreshRamAsync(measureScript: false);
        });
    }

    private void OnProcessKilled(ScriptProcessInfo info)
    {
        RunOnDispatcher(() =>
        {
            SyncRunningState();
            _ = RefreshRamAsync(measureScript: false);
        });
    }

    private void OnProcessTerminated(ScriptProcessInfo info)
    {
        RunOnDispatcher(() =>
        {
            SyncRunningState();
            _ = RefreshRamAsync(measureScript: false);
        });
    }

    private void OnProcessFailed(ScriptProcessInfo info, Exception exception)
    {
        RunOnDispatcher(() =>
        {
            AppendOutput($"Script {info.Pid} ({info.Filename}) failed: {exception.Message}");
            SyncRunningState();
            _ = RefreshRamAsync(measureScript: false);
        });
    }

    private void RunOnDispatcher(Action action)
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;
        if (dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }

    private EditorDocumentViewModel? FindOpenDocument(string canonicalPath, Guid? serverId) =>
        Documents.FirstOrDefault(document =>
            ReferenceEquals(document.OriginGame, session.Current)
            && string.Equals(document.Path, canonicalPath, StringComparison.Ordinal)
            && (serverId is null || document.OriginServerGuid == serverId));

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

    private void HandleFileChanged(FileChangedEvent fileChanged)
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        if (fileChanged.ServerId == currentServerId)
            _ = Explorer.RefreshAsync();

        if (fileChanged.IsDirectory)
            return;

        foreach (var document in Documents)
        {
            // A document's identity includes the session it was opened from; a file
            // change in a later session says nothing about an older session's tab.
            if (!ReferenceEquals(document.OriginGame, session.Current)
                || !string.Equals(document.Path, fileChanged.Path, StringComparison.Ordinal)
                || document.OriginServerGuid != fileChanged.ServerId)
            {
                continue;
            }

            if (string.Equals(fileChanged.Kind, "deleted", StringComparison.Ordinal))
                document.MarkChangedExternally();
            else
                _ = VerifyFileChangedOnDiskAsync(document, fileChanged.ServerId);
        }
    }

    /// <summary>
    /// Decides whether a created/changed notification for an open document is a genuine
    /// external change. The editor's own saves publish the same notification as terminal
    /// or script writes, so the current on-disk content is compared with the document's
    /// last opened/saved snapshot instead of trusting the notification alone (which made
    /// the tab badge appear after virtually every save, depending on event ordering).
    /// </summary>
    private async Task VerifyFileChangedOnDiskAsync(EditorDocumentViewModel document, Guid serverId)
    {
        var game = session.Current;
        FileContentView? current;
        try
        {
            current = await session.Queries.QueryAsync(new GetFileContentQuery(serverId, document.Path));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            return;
        }

        if (Volatile.Read(ref isDisposed) != 0
            || !ReferenceEquals(session.Current, game)
            || !Documents.Contains(document))
        {
            return;
        }

        await document.NoteFileChangedOnDiskAsync(current);
    }

    private async Task RefreshServerInfoAsync()
    {
        try
        {
            var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
            currentServerId = profile.CurrentServerId;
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
        var host = ActiveDocument?.Hostname is { Length: > 0 } documentHost
            ? documentHost
            : CurrentServerName.Length > 0 ? CurrentServerName : "server";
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
            {
                subscribedDocument.PropertyChanged -= OnActiveDocumentPropertyChanged;
                subscribedDocument.Diagnostics.CollectionChanged -= OnActiveDiagnosticsChanged;
            }
            subscribedDocument = ActiveDocument;
            if (subscribedDocument is not null)
            {
                subscribedDocument.PropertyChanged += OnActiveDocumentPropertyChanged;
                subscribedDocument.Diagnostics.CollectionChanged += OnActiveDiagnosticsChanged;
            }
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
            ProblemsCount = 0;
            IsActiveScriptDocument = false;
            IsRunRamExceeded = false;
            IsActiveScriptRunning = false;
            RunStopText = "Run Script";
            RunToolTipText = string.Empty;
            RunOrStopCommand.NotifyCanExecuteChanged();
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
        ProblemsCount = document.Diagnostics.Count;
        IsActiveScriptDocument = document.IsScript;
        IsActiveScriptRunning = document.IsScript && IsRunning(document);
        RunStopText = IsActiveScriptRunning ? "Stop Script" : "Run Script";
        IsRunRamExceeded = document.IsScript && ComputeRunRamExceeded(document);
        var requiredRam = RequiredRamGb(document) ?? 0;
        var availableRam = AvailableRamGb(document) ?? 0;
        RunToolTipText = !(document.IsScript && document.Path.Length > 0)
            ? "Only .cs/.cx scripts can be run"
            : !ReferenceEquals(document.OriginGame, session.Current)
                ? "Save this document into the current game before running"
                : IsRunRamExceeded
                ? FormattableString.Invariant(
                    $"Not enough RAM on {document.Hostname}: needs {requiredRam:N2} GB, {availableRam:N2} GB available.")
                : string.Empty;
        UpdateScriptMemoryDisplay(document);
        RunOrStopCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(HasUnsavedDocuments));
        RebuildBreadcrumbs();
    }

    private void OnActiveDiagnosticsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        if (sender is EditorDocumentViewModel { } document && ReferenceEquals(document, ActiveDocument))
            ProblemsCount = document.Diagnostics.Count;
    }

    private void OnActiveDocumentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(EditorDocumentViewModel.Text):
                RefreshActiveProjections();
                if (sender is EditorDocumentViewModel editedDocument)
                    ScheduleBufferRamMeasurement(editedDocument);
                break;
            case nameof(EditorDocumentViewModel.IsDirty):
            case nameof(EditorDocumentViewModel.Path):
            case nameof(EditorDocumentViewModel.DocumentName):
            case nameof(EditorDocumentViewModel.ModifiedText):
            case nameof(EditorDocumentViewModel.CaretLine):
            case nameof(EditorDocumentViewModel.CaretColumn):
            case nameof(EditorDocumentViewModel.RunThreads):
                RefreshActiveProjections();
                break;
        }
    }

    private void ScheduleBufferRamMeasurement(EditorDocumentViewModel document)
    {
        if (!document.IsScript || !ReferenceEquals(document, ActiveDocument))
            return;

        // Invalidate an in-flight result as soon as the buffer changes, not only
        // when the debounced replacement measurement eventually starts.
        Interlocked.Increment(ref ramRefreshVersion);
        var replacement = new CancellationTokenSource();
        var previous = Interlocked.Exchange(ref ramMeasurementDebounce, replacement);
        previous?.Cancel();
        previous?.Dispose();
        _ = MeasureBufferAfterDebounceAsync(document, replacement);
    }

    private async Task MeasureBufferAfterDebounceAsync(
        EditorDocumentViewModel document,
        CancellationTokenSource debounce)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(300), debounce.Token);
            if (Volatile.Read(ref isDisposed) == 0
                && ReferenceEquals(ActiveDocument, document)
                && ReferenceEquals(Volatile.Read(ref ramMeasurementDebounce), debounce))
            {
                await RefreshRamAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // A newer edit or active-document change superseded this measurement.
        }
        finally
        {
            Interlocked.CompareExchange(ref ramMeasurementDebounce, null, debounce);
            debounce.Dispose();
        }
    }

    private void CancelPendingBufferMeasurement()
    {
        var pending = Interlocked.Exchange(ref ramMeasurementDebounce, null);
        pending?.Cancel();
        pending?.Dispose();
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
                NavigationRequested?.Invoke();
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
        await RefreshRamAsync();
    }

    private void SubscribeToGame(IGame game)
    {
        gameEventSubscription?.Dispose();
        fileEventSubscription?.Dispose();
        gameEventSubscription = null;
        fileEventSubscription = null;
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

        fileEventSubscription = game.Events
            .OfType<FileChangedEvent>()
            .Subscribe(
                fileChanged =>
                {
                    if (dispatcher.CheckAccess())
                        HandleFileChanged(fileChanged);
                    else
                        dispatcher.BeginInvoke(new Action(() => HandleFileChanged(fileChanged)));
                },
                error => System.Diagnostics.Trace.TraceError("Editor file-event stream failed: {0}", error));
        subscriptions.Add(fileEventSubscription);
    }

    private async Task RefreshAfterLocationChangeAsync()
    {
        await RefreshServerInfoAsync();
        await Explorer.LoadRootAsync();
        await RefreshRamAsync();
    }
}
