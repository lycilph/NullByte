using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Presentation.Services;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Owns the editor workspace: the set of open documents (tabs), panel visibility,
/// find/replace state, the explorer tree, per-document debounced RAM measurement,
/// the problems/output log, and persistence through Core file commands. Everything
/// player-visible beyond the single AvalonEdit surface lives here or in
/// <see cref="EditorDocumentViewModel"/>; the view only adapts AvalonEdit mechanics.
/// </summary>
public partial class EditorViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan RamDebounceDelay = TimeSpan.FromMilliseconds(500);
    private const int MaxOutputLines = 200;
    private const double RamBarWidth = 234;

    private readonly IUserDialogService dialogs;
    private readonly IGameSession? session;
    private readonly IScriptLauncher? scriptLauncher;
    private readonly Dispatcher? dispatcher;
    private readonly Dictionary<EditorDocumentViewModel, CancellationTokenSource> ramCancellations = [];
    private readonly Dictionary<EditorDocumentViewModel, int> ramGenerations = [];
    private readonly HashSet<string> editorRunScripts = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<int, string> editorRunPids = [];
    private IDisposable? gameSubscription;
    private IGame? subscribedGame;
    private EditorDocumentViewModel? diagnosticsSource;
    private bool disposed;

    public EditorViewModel(
        IUserDialogService dialogs,
        IGameSession? session = null,
        IScriptLauncher? scriptLauncher = null)
    {
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        this.session = session;
        this.scriptLauncher = scriptLauncher;
        dispatcher = Application.Current?.Dispatcher;

        Explorer = new FileExplorerViewModel(
            ListDirectoryAsync,
            GetCurrentServerNameAsync,
            path => OpenFileAsync("/" + path),
            path => Documents.Any(document =>
                document.IsDirty &&
                (string.Equals(document.OpenedPath, path, StringComparison.Ordinal) ||
                 string.Equals(document.FilePath, path, StringComparison.Ordinal))));

        var initial = CreateDocument();
        Documents.Add(initial);
        SelectedDocument = initial;

        if (scriptLauncher is not null)
        {
            scriptLauncher.ProcessStarted += OnProcessStarted;
            scriptLauncher.ProcessCompleted += OnProcessCompleted;
            scriptLauncher.ProcessFailed += OnProcessFailed;
            scriptLauncher.ProcessTerminated += OnProcessTerminated;
        }

        if (session is not null)
        {
            session.Changed += OnSessionChanged;
            try
            {
                SubscribeToCurrentGame(session.Current);
                _ = Explorer.RefreshAsync();
                _ = RefreshHostRamAsync();
            }
            catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
            {
                System.Diagnostics.Trace.TraceError("Could not initialise editor session subscriptions: {0}", exception);
            }
        }
    }

    /// <summary>Delay used before a RAM measurement runs; overridable by tests for deterministic scheduling.</summary>
    internal Func<TimeSpan, CancellationToken, Task> RamDelay { get; set; } =
        static (delay, cancellationToken) => Task.Delay(delay, cancellationToken);

    public event Action? UndoRequested;
    public event Action? RedoRequested;
    public event Action<EditorSearchAction>? SearchRequested;

    /// <summary>Raised when a problem is activated; the view scrolls to the position and places the caret.</summary>
    public event Action<int, int>? GoToLineRequested;

    /// <summary>Raised by the editor's Workspace button; shell navigation returns to the workspace without closing documents.</summary>
    public event Action? ExitRequested;

    /// <summary>Raised when the editor requests shell navigation to Settings.</summary>
    public event Action? SettingsRequested;

    public FileExplorerViewModel Explorer { get; }

    public ObservableCollection<EditorDocumentViewModel> Documents { get; } = [];

    [ObservableProperty]
    public partial EditorDocumentViewModel SelectedDocument { get; set; } = null!;

    // Compatibility projections for EditorWorkspaceViewModel. Document state remains
    // owned by the selected tab; these members keep the workspace RAM/run panel decoupled
    // from the tab collection implementation.
    public string FilePath
    {
        get => SelectedDocument?.FilePath ?? string.Empty;
        set
        {
            if (SelectedDocument is not null)
                SelectedDocument.FilePath = value;
        }
    }

    public string DocumentName => SelectedDocument?.DocumentName ?? "Untitled";

    public string DocumentServerName => SelectedDocument?.DocumentServerName ?? string.Empty;

    public bool IsDirty => SelectedDocument?.IsDirty ?? false;

    [ObservableProperty]
    public partial bool IsExplorerVisible { get; set; } = true;

    [ObservableProperty]
    public partial bool IsRamPanelVisible { get; set; } = true;

    [ObservableProperty]
    public partial bool IsBottomPanelVisible { get; set; } = true;

    [ObservableProperty]
    public partial bool IsFindVisible { get; set; }

    [ObservableProperty]
    public partial bool IsGoToLineVisible { get; set; }

    [ObservableProperty]
    public partial bool IsProblemsTabSelected { get; set; } = true;

    [ObservableProperty]
    public partial string FindText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReplaceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool MatchCase { get; set; }

    [ObservableProperty]
    public partial string SearchStatus { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string FileStatus { get; private set; } = "No file open.";

    [ObservableProperty]
    public partial string CursorPositionDisplay { get; private set; } = "Ln 1, Col 1";

    [ObservableProperty]
    public partial bool CanUndo { get; private set; }

    [ObservableProperty]
    public partial bool CanRedo { get; private set; }

    public ObservableCollection<string> OutputLines { get; } = [];

    public string BreadcrumbDisplay
    {
        get
        {
            var document = SelectedDocument;
            if (document is null)
                return string.Empty;
            var server = string.IsNullOrEmpty(document.DocumentServerName) ? "server" : document.DocumentServerName;
            var path = string.IsNullOrEmpty(document.FilePath) ? document.DocumentName : document.FilePath;
            var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return segments.Length == 0
                ? $"{server} › {document.DocumentName}"
                : $"{server} › {string.Join(" › ", segments)}";
        }
    }

    public int ErrorCount => SelectedDocument?.Diagnostics.Count(diagnostic => diagnostic.Severity == ScriptRamDiagnosticSeverity.Error) ?? 0;

    public int WarningCount => SelectedDocument?.Diagnostics.Count(diagnostic => diagnostic.Severity == ScriptRamDiagnosticSeverity.Warning) ?? 0;

    public bool HasDiagnostics => ErrorCount + WarningCount > 0;

    public bool HasNoDiagnostics => !HasDiagnostics;

    public string HostSummaryDisplay { get; private set; } = "Host RAM unavailable — open a file on a server.";

    public string HostRamPillDisplay => HostRamGb is { } total
        ? $"RAM: {(HostUsedRamGb ?? 0):F1} / {total:F1} GB ({HostRamUsagePercent:F0}%)"
        : "RAM: unavailable";

    public double HostRamUsagePercent => HostRamGb is { } total && total > 0
        ? Math.Clamp((HostUsedRamGb ?? 0) / total * 100, 0, 100)
        : 0;

    public double RamBarUsedWidth { get; private set; }

    public double RamBarScriptWidth { get; private set; }

    public bool CanSearch => !string.IsNullOrEmpty(FindText);

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;

        if (session is not null)
            session.Changed -= OnSessionChanged;
        gameSubscription?.Dispose();
        subscribedGame = null;

        if (scriptLauncher is not null)
        {
            scriptLauncher.ProcessStarted -= OnProcessStarted;
            scriptLauncher.ProcessCompleted -= OnProcessCompleted;
            scriptLauncher.ProcessFailed -= OnProcessFailed;
            scriptLauncher.ProcessTerminated -= OnProcessTerminated;
        }

        foreach (var document in Documents.ToArray())
            CancelRamMeasurement(document);
    }

    // --- panel toggles -------------------------------------------------------

    [RelayCommand]
    private void ExitEditor() => ExitRequested?.Invoke();

    [RelayCommand]
    private void OpenSettings() => SettingsRequested?.Invoke();

    [RelayCommand]
    private Task ShowHelpAsync() => dialogs.ShowInformationAsync(
        "EDITOR HELP",
        "KEYBOARD SHORTCUTS\n" +
        "Ctrl+S  Save the active document\n" +
        "Ctrl+W  Close the active tab\n" +
        "Ctrl+Tab / Ctrl+PageDown  Next tab\n" +
        "Ctrl+PageUp  Previous tab\n" +
        "Ctrl+F  Find    Ctrl+H  Find and replace\n" +
        "Ctrl+G  Go to line\n" +
        "Ctrl+Z / Ctrl+Y  Undo / redo\n" +
        "Alt+Z  Toggle word wrap\n\n" +
        "RUN AND MEMORY\n" +
        "Run Script saves the active .cs file before starting it. A failed save prevents launch.\n" +
        "Script Memory is a static estimate (1.6 GB base plus distinct API costs and included files). " +
        "The host RAM display counts live process reservations.\n" +
        "Plain-text documents cannot be run or measured. Script Print output appears in the Workspace terminal.");

    [RelayCommand]
    private void ToggleExplorer() => IsExplorerVisible = !IsExplorerVisible;

    [RelayCommand]
    private void ToggleRamPanel() => IsRamPanelVisible = !IsRamPanelVisible;

    [RelayCommand]
    private void ToggleBottomPanel() => IsBottomPanelVisible = !IsBottomPanelVisible;

    [RelayCommand]
    private void ShowProblems() => IsProblemsTabSelected = true;

    [RelayCommand]
    private void ShowOutput() => IsProblemsTabSelected = false;

    public void ShowFindWidget() => IsFindVisible = true;

    [RelayCommand]
    public void HideFindWidget() => IsFindVisible = false;

    public void ShowGoToLine() => IsGoToLineVisible = true;

    public void HideGoToLine() => IsGoToLineVisible = false;

    // --- documents -----------------------------------------------------------

    [RelayCommand]
    private async Task NewDocumentAsync()
    {
        var document = CreateDocument();
        Documents.Add(document);
        SelectedDocument = document;
        FileStatus = "New document.";
        ResetEditorState();
    }

    [RelayCommand]
    private Task OpenFileAsync() => OpenFileAsync(SelectedDocument.FilePath);

    /// <summary>Opens a virtual file in a new tab (or activates its tab when already open).</summary>
    public async Task<bool> OpenFileAsync(string path, bool createIfMissing = false)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            await dialogs.ShowInformationAsync("Open file", "Enter a virtual file path first.");
            return false;
        }

        if (session is null)
        {
            await dialogs.ShowErrorAsync("Open file failed", "The game session is not available.");
            return false;
        }

        var game = session.Current;
        var queries = session.Queries;
        FileContentView? file;
        ServerDetailsView? server;
        PlayerProfileView profile;
        string? createdHostname = null;
        DateTimeOffset? createdModifiedAt = null;
        try
        {
            profile = await queries.QueryAsync(new GetPlayerProfileQuery());
            if (profile.CurrentServerId is not { } currentServerId)
            {
                await dialogs.ShowErrorAsync("Open file failed", "The player is not connected to a server.");
                return false;
            }

            var resolvedPath = path.StartsWith('/')
                ? path[1..]
                : profile.CurrentDirectory.Length == 0
                    ? path
                    : profile.CurrentDirectory + "/" + path;

            file = await queries.QueryAsync(new GetFileContentQuery(currentServerId, resolvedPath));
            if (file is null && createIfMissing)
            {
                var createResult = await game.SubmitAsync(
                    new EditorFileCommand(EditorFileOperation.Write, path, string.Empty, currentServerId.ToString()),
                    new Actor(ActorKind.Ui, string.Empty));
                if (!createResult.IsSuccess || createResult.Value is null)
                {
                    await dialogs.ShowErrorAsync(
                        "Create file failed",
                        createResult.Message ?? $"Could not create file: {path}");
                    return false;
                }

                var createdFile = createResult.Value;
                file = new FileContentView(
                    currentServerId,
                    createdFile.Path,
                    createdFile.Content,
                    createdFile.ModifiedAt,
                    createdFile.ModifiedAt);
                createdHostname = createdFile.Hostname;
                createdModifiedAt = createdFile.ModifiedAt;
            }

            server = await queries.QueryAsync(new GetServerDetailsQuery(currentServerId));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await dialogs.ShowErrorAsync("Open file failed", exception.Message);
            return false;
        }

        if (!ReferenceEquals(session.Current, game))
        {
            await dialogs.ShowErrorAsync(
                "Open file failed",
                "The active game session changed while the file was being opened. Retry the operation.");
            return false;
        }

        if (file is null)
        {
            await dialogs.ShowErrorAsync("Open file failed", $"File not found: {path}");
            return false;
        }

        var existing = Documents.FirstOrDefault(document =>
            string.Equals(document.OpenedServerId, file.ServerId.ToString(), StringComparison.Ordinal) &&
            string.Equals(document.OpenedPath, file.Path, StringComparison.Ordinal));
        if (existing is not null)
        {
            SelectedDocument = existing;
            FileStatus = $"Opened {file.Path} on {existing.DocumentServerName}.";
            return true;
        }

        var opened = CreateDocument();
        opened.SetDocument(file.Path, file.Content);
        opened.FilePath = file.Path;
        opened.OpenedServerId = file.ServerId.ToString();
        opened.OpenedPath = file.Path;
        opened.OpenedGame = game;
        opened.OpenedFileModifiedAt = createdModifiedAt ?? file.Modified;
        opened.SetOpenedServerName(createdHostname ?? server?.Hostname ?? file.ServerId.ToString());
        Documents.Add(opened);
        SelectedDocument = opened;
        FileStatus = $"Opened {file.Path} on {opened.DocumentServerName}.";
        return true;
    }

    [RelayCommand]
    private async Task SaveFileAsync() => _ = await SaveDocumentAsync(SelectedDocument);

    /// <summary>Saves one document through the typed Core editor command, preserving the DECISIONS #28 identity checks.</summary>
    public async Task<bool> SaveDocumentAsync(EditorDocumentViewModel document)
    {
        ArgumentNullException.ThrowIfNull(document);

        if (string.IsNullOrWhiteSpace(document.FilePath))
        {
            await dialogs.ShowInformationAsync("Save file", "Enter a virtual file path first.");
            return false;
        }

        if (session is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", "The game session is not available.");
            return false;
        }

        var game = session.Current;
        PlayerProfileView profile;
        try
        {
            profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await dialogs.ShowErrorAsync("Save file failed", exception.Message);
            return false;
        }

        if (!ReferenceEquals(game, session.Current))
        {
            await dialogs.ShowErrorAsync("Save file failed", "The active game session changed while the player profile was being read.");
            return false;
        }

        var currentServerId = profile.CurrentServerId?.ToString("D");
        if (currentServerId is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", "The player is not connected to a server.");
            return false;
        }

        var isSavingOpenedFile = document.OpenedServerId is not null
            && string.Equals(document.FilePath, document.OpenedPath, StringComparison.Ordinal);
        if (isSavingOpenedFile
            && (!ReferenceEquals(game, document.OpenedGame)
                || !string.Equals(currentServerId, document.OpenedServerId, StringComparison.Ordinal)))
        {
            await dialogs.ShowErrorAsync(
                "Save file failed",
                $"'{document.OpenedPath}' belongs to {document.DocumentServerName} in the game session where it was opened. The active server or game session has changed. Return to the original session and server, or change the path to save a copy in the current session.");
            return false;
        }

        // Open-file paths are canonical and server-root-relative. Resolve them as absolute
        // paths so the command handler does not prepend the current working directory again.
        var savePath = isSavingOpenedFile ? "/" + document.OpenedPath : document.FilePath;

        // Persist an immutable snapshot. The user may continue editing while the
        // owner-thread command is pending; only this snapshot may be marked clean.
        var contentSnapshot = document.Text;
        CommandResult<EditorFileResult> result;
        try
        {
            result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    savePath,
                    contentSnapshot,
                    currentServerId,
                    isSavingOpenedFile ? document.OpenedFileModifiedAt : null),
                new Actor(ActorKind.Ui, string.Empty));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await dialogs.ShowErrorAsync("Save file failed", exception.Message);
            return false;
        }

        if (!result.IsSuccess || result.Value is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", result.Message ?? "The file could not be saved.");
            return false;
        }

        var file = result.Value;
        document.FilePath = file.Path;
        document.OpenedPath = file.Path;
        document.OpenedServerId = file.ServerId;
        document.OpenedGame = game;
        document.OpenedFileModifiedAt = file.ModifiedAt;
        document.SetDisplayName(file.Path);
        document.SetOpenedServerName(file.Hostname);
        document.MarkSaved(contentSnapshot);
        if (ReferenceEquals(document, SelectedDocument))
            FileStatus = $"[ Wrote {CountLines(contentSnapshot)} lines to {file.Path} ]";
        AppendOutput($"[ Wrote {CountLines(contentSnapshot)} lines to {file.Path} ]");
        await Explorer.RefreshAsync();
        return true;
    }

    [RelayCommand]
    private async Task CloseDocumentAsync(EditorDocumentViewModel? document)
    {
        var target = document ?? SelectedDocument;
        if (target is null)
            return;

        if (target.IsDirty && !await dialogs.ConfirmAsync(
                "Close document",
                $"The document '{target.DocumentName}' has unsaved changes. Close it and discard them?"))
            return;

        var index = Documents.IndexOf(target);
        CancelRamMeasurement(target);
        target.RamRefreshRequested -= OnDocumentRamRefreshRequested;

        if (ReferenceEquals(SelectedDocument, target))
        {
            if (Documents.Count == 1)
            {
                var replacement = CreateDocument(useDefaultName: true);
                Documents.Add(replacement);
                SelectedDocument = replacement;
                Documents.Remove(target);
                FileStatus = "New document.";
                return;
            }

            // Activate the neighbour before removing the old tab. The view captures
            // the outgoing document's caret, selection and scroll state during the
            // selection change; collection removal then prunes its cached TextDocument.
            var neighbourIndex = index < Documents.Count - 1 ? index + 1 : index - 1;
            SelectedDocument = Documents[neighbourIndex];
        }

        Documents.Remove(target);
    }

    /// <summary>Activates the next open document (wrapping around); used for Ctrl+Tab/Ctrl+PageDown.</summary>
    public void ActivateNextDocument() => ActivateDocumentByOffset(1);

    /// <summary>Activates the previous open document (wrapping around); used for Ctrl+PageUp.</summary>
    public void ActivatePreviousDocument() => ActivateDocumentByOffset(-1);

    private void ActivateDocumentByOffset(int offset)
    {
        if (Documents.Count < 2)
            return;
        var index = Documents.IndexOf(SelectedDocument);
        SelectedDocument = Documents[(index + offset + Documents.Count) % Documents.Count];
    }

    // --- run -----------------------------------------------------------------

    [RelayCommand]
    private async Task RunFileAsync()
    {
        var document = SelectedDocument;

        if (scriptLauncher is null)
        {
            await dialogs.ShowErrorAsync("Run script failed", "Scripting is not available in this session.");
            return;
        }

        if (string.IsNullOrWhiteSpace(document.FilePath))
        {
            await dialogs.ShowInformationAsync("Run script", "Enter a virtual file path and save the document before running it.");
            return;
        }

        if (document.IsDirty && !await SaveDocumentAsync(document))
            return;

        var hostname = document.DocumentServerName;
        var filename = document.OpenedPath ?? document.FilePath;
        if (string.IsNullOrWhiteSpace(hostname))
        {
            await dialogs.ShowErrorAsync("Run script failed", "The document is not associated with a server. Save it on the current server first.");
            return;
        }

        editorRunScripts.Add(RunKey(hostname, filename));

        ScriptStartResult result;
        try
        {
            result = await scriptLauncher.StartAsync(hostname, filename, [], 1);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            editorRunScripts.Remove(RunKey(hostname, filename));
            await dialogs.ShowErrorAsync("Run script failed", exception.Message);
            return;
        }

        if (!result.Succeeded || result.Pid <= 0)
        {
            editorRunScripts.Remove(RunKey(hostname, filename));
            AppendOutput($"✖ {filename} failed to start: {result.FailureMessage}");
            await dialogs.ShowErrorAsync("Run script failed", result.FailureMessage ?? "The script could not be started.");
            return;
        }

        var ramText = document.RamCost is { } ram ? $", {ram:F2} GB" : string.Empty;
        AppendOutput($"▶ running {filename} — pid {result.Pid}, 1 thread{ramText}");
        _ = RefreshHostRamAsync();
    }

    private void OnProcessStarted(ScriptProcessInfo info)
    {
        InvokeOnUiThread(() =>
        {
            var key = RunKey(info.Hostname, info.Filename);
            if (!editorRunScripts.Contains(key))
                return;
            editorRunPids[info.Pid] = key;
            AppendOutput($"▶ pid {info.Pid} started ({info.Filename}, {info.RamCost:F2} GB)");
            _ = RefreshHostRamAsync();
        });
    }

    private void OnProcessCompleted(ScriptProcessInfo info)
    {
        InvokeOnUiThread(() =>
        {
            if (!editorRunPids.ContainsKey(info.Pid))
                return;
            AppendOutput($"✔ pid {info.Pid} completed");
        });
    }

    private void OnProcessFailed(ScriptProcessInfo info, Exception exception)
    {
        InvokeOnUiThread(() =>
        {
            if (!editorRunPids.ContainsKey(info.Pid))
                return;
            AppendOutput($"✖ pid {info.Pid} failed: {exception.Message}");
        });
    }

    private void OnProcessTerminated(ScriptProcessInfo info)
    {
        InvokeOnUiThread(() =>
        {
            if (!editorRunPids.Remove(info.Pid, out var key))
                return;
            editorRunScripts.Remove(key);
            if (info.State == ScriptProcessState.Killed)
                AppendOutput($"■ pid {info.Pid} stopped");
            _ = RefreshHostRamAsync();
        });
    }

    private static string RunKey(string hostname, string filename) => $"{hostname}\n{filename}";

    // --- undo/redo/search (view executes against the active AvalonEdit document) ---

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo() => UndoRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo() => RedoRequested?.Invoke();

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void FindNext() => SearchRequested?.Invoke(EditorSearchAction.FindNext);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void FindPrevious() => SearchRequested?.Invoke(EditorSearchAction.FindPrevious);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void ReplaceCurrent() => SearchRequested?.Invoke(EditorSearchAction.ReplaceCurrent);

    [RelayCommand(CanExecute = nameof(CanSearch))]
    private void ReplaceAll() => SearchRequested?.Invoke(EditorSearchAction.ReplaceAll);

    [RelayCommand]
    private void ClearOutput() => OutputLines.Clear();

    [RelayCommand]
    private void GoToDiagnostic(ScriptRamDiagnostic? diagnostic)
    {
        if (diagnostic is { Line: > 0 })
            GoToLineRequested?.Invoke(diagnostic.Line, Math.Max(1, diagnostic.Column));
    }

    public void UpdateUndoState(bool canUndo, bool canRedo)
    {
        CanUndo = canUndo;
        CanRedo = canRedo;
    }

    public void SetSearchStatus(string status) => SearchStatus = status;

    public void SetCursorPosition(int line, int column) =>
        CursorPositionDisplay = $"Ln {line}, Col {column}";

    /// <summary>Appends a timestamped line to the output log (used by saves, measurements and script runs).</summary>
    public void AppendOutput(string line)
    {
        OutputLines.Add($"[{DateTime.Now:HH:mm:ss}] {line}");
        while (OutputLines.Count > MaxOutputLines)
            OutputLines.RemoveAt(0);
    }

    // --- RAM measurement (debounced, per document) ---------------------------

    private void OnDocumentRamRefreshRequested(EditorDocumentViewModel document)
    {
        if (disposed)
            return;

        CancelRamMeasurement(document);
        var generation = NextRamGeneration(document);
        if (scriptLauncher is null)
            return;

        var cancellation = new CancellationTokenSource();
        ramCancellations[document] = cancellation;

        var hostname = string.IsNullOrWhiteSpace(document.DocumentServerName) ? null : document.DocumentServerName;
        var filename = document.OpenedPath
            ?? (string.IsNullOrWhiteSpace(document.FilePath) ? "Untitled.cs" : document.FilePath);
        _ = MeasureRamAsync(document, generation, hostname, filename, document.Text, cancellation.Token);
    }

    private async Task MeasureRamAsync(
        EditorDocumentViewModel document,
        int generation,
        string? hostname,
        string filename,
        string text,
        CancellationToken cancellationToken)
    {
        try
        {
            await RamDelay(RamDebounceDelay, cancellationToken);
            var result = await scriptLauncher!.MeasureRamForSourceAsync(hostname, filename, text, cancellationToken);
            if (disposed || cancellationToken.IsCancellationRequested
                || !IsCurrentRamGeneration(document, generation) || !Documents.Contains(document))
                return;

            var previousRam = document.RamCost;
            document.ApplyRamMeasurement(result);
            RefreshHostRamState();
            if (result.Succeeded && previousRam != result.RamCost)
                AppendOutput($"RAM measured for {document.DocumentName}: {result.RamCost:F2} GB");
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer typing, a tab close, or disposal.
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("RAM measurement for '{0}' failed: {1}", document.DocumentName, exception);
        }
    }

    private int NextRamGeneration(EditorDocumentViewModel document)
    {
        var generation = (ramGenerations.GetValueOrDefault(document) + 1);
        ramGenerations[document] = generation;
        return generation;
    }

    private bool IsCurrentRamGeneration(EditorDocumentViewModel document, int generation) =>
        ramGenerations.GetValueOrDefault(document) == generation;

    private void CancelRamMeasurement(EditorDocumentViewModel document)
    {
        if (ramCancellations.Remove(document, out var cancellation))
        {
            cancellation.Cancel();
            cancellation.Dispose();
        }
    }

    // --- host RAM state --------------------------------------------------------

    private async Task RefreshHostRamAsync()
    {
        if (disposed)
            return;

        double? total = null;
        double? used = null;
        var document = SelectedDocument;
        if (session is not null && scriptLauncher is not null && document is not null)
        {
            try
            {
                Guid? serverId = Guid.TryParse(document.OpenedServerId, out var openedId) ? openedId : null;
                if (serverId is null)
                {
                    var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
                    serverId = profile.CurrentServerId;
                }

                if (serverId is { } currentServerId)
                {
                    var details = await session.Queries.QueryAsync(new GetServerDetailsQuery(currentServerId));
                    total = details?.RamGb;
                }

                if (!string.IsNullOrWhiteSpace(document.DocumentServerName))
                    used = scriptLauncher.GetUsedRam(document.DocumentServerName);
            }
            catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
            {
                total = null;
                used = null;
            }
        }

        HostRamGb = total;
        HostUsedRamGb = used;
        RefreshHostRamState();
    }

    private double? HostRamGb { get; set; }

    private double? HostUsedRamGb { get; set; }

    private void RefreshHostRamState()
    {
        var document = SelectedDocument;
        if (HostRamGb is not { } total || total <= 0)
        {
            HostSummaryDisplay = "Host RAM unavailable — open a file on a server.";
            RamBarUsedWidth = 0;
            RamBarScriptWidth = 0;
            NotifyHostRamStateChanged();
            return;
        }

        var used = HostUsedRamGb ?? 0;
        var script = document?.RamCost ?? 0;
        var serverName = string.IsNullOrEmpty(document?.DocumentServerName) ? "server" : document.DocumentServerName;
        HostSummaryDisplay =
            $"{serverName}: {total:F2} GB · running processes {used:F2} GB\n" +
            $"this script: {script:F2} GB · free afterwards {Math.Max(0, total - used - script):F2} GB";

        RamBarUsedWidth = Math.Clamp(used / total, 0, 1) * RamBarWidth;
        RamBarScriptWidth = Math.Clamp(script / total, 0, 1) * RamBarWidth;
        if (RamBarUsedWidth + RamBarScriptWidth > RamBarWidth)
            RamBarScriptWidth = Math.Max(0, RamBarWidth - RamBarUsedWidth);
        NotifyHostRamStateChanged();
    }

    private void NotifyHostRamStateChanged()
    {
        OnPropertyChanged(nameof(HostSummaryDisplay));
        OnPropertyChanged(nameof(HostRamPillDisplay));
        OnPropertyChanged(nameof(HostRamUsagePercent));
        OnPropertyChanged(nameof(RamBarUsedWidth));
        OnPropertyChanged(nameof(RamBarScriptWidth));
    }

    // --- explorer plumbing -----------------------------------------------------

    private async Task<IReadOnlyList<DirectoryEntryView>> ListDirectoryAsync(string directory)
    {
        if (session is null)
            return [];
        try
        {
            var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
            if (profile.CurrentServerId is not { } serverId)
                return [];
            var listing = await session.Queries.QueryAsync(new GetDirectoryListingQuery(serverId, directory));
            return listing?.Entries.ToArray() ?? [];
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException or NotSupportedException)
        {
            return [];
        }
    }

    private async Task<string?> GetCurrentServerNameAsync()
    {
        if (session is null)
            return null;
        try
        {
            var profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
            if (profile.CurrentServerId is not { } serverId)
                return null;
            var details = await session.Queries.QueryAsync(new GetServerDetailsQuery(serverId));
            return details?.Hostname;
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException or NotSupportedException)
        {
            return null;
        }
    }

    private void OnSessionChanged(IGame game)
    {
        SubscribeToCurrentGame(game);
        _ = Explorer.RefreshAsync();
        _ = RefreshHostRamAsync();
    }

    private void SubscribeToCurrentGame(IGame game)
    {
        if (disposed || (ReferenceEquals(subscribedGame, game) && gameSubscription is not null))
            return;

        gameSubscription?.Dispose();
        subscribedGame = game;
        if (game.Events is not { } events)
            return;

        IObservable<PlayerLocationChangedEvent> stream = events.OfType<PlayerLocationChangedEvent>();
        if (dispatcher is not null)
            stream = stream.ObserveOn(new DispatcherSynchronizationContext(dispatcher));

        gameSubscription = stream.Subscribe(
            locationEvent =>
            {
                _ = Explorer.RefreshAsync();
                _ = RefreshHostRamAsync();
            },
            error => System.Diagnostics.Trace.TraceError("Editor location stream failed: {0}", error));
    }

    // --- document/selection plumbing ------------------------------------------

    private EditorDocumentViewModel CreateDocument(bool useDefaultName = false)
    {
        var document = new EditorDocumentViewModel();
        document.RamRefreshRequested += OnDocumentRamRefreshRequested;
        if (useDefaultName)
            return document;

        var untitledNumber = 1;
        foreach (var existing in Documents)
        {
            if (existing.DocumentName.StartsWith("Untitled", StringComparison.Ordinal))
                untitledNumber++;
        }

        if (untitledNumber > 1)
            document.SetDisplayName($"Untitled {untitledNumber}");
        return document;
    }

    partial void OnSelectedDocumentChanged(EditorDocumentViewModel value)
    {
        if (diagnosticsSource is not null)
        {
            diagnosticsSource.Diagnostics.CollectionChanged -= OnDiagnosticsChanged;
            diagnosticsSource.PropertyChanged -= OnDocumentPropertyChanged;
            diagnosticsSource = null;
        }

        CanUndo = false;
        CanRedo = false;

        if (value is not null)
        {
            diagnosticsSource = value;
            value.Diagnostics.CollectionChanged += OnDiagnosticsChanged;
            value.PropertyChanged += OnDocumentPropertyChanged;
        }

        OnPropertyChanged(nameof(BreadcrumbDisplay));
        OnPropertyChanged(nameof(FilePath));
        OnPropertyChanged(nameof(DocumentName));
        OnPropertyChanged(nameof(DocumentServerName));
        OnPropertyChanged(nameof(IsDirty));
        OnDiagnosticsChanged();
        _ = RefreshHostRamAsync();
    }

    private void OnDiagnosticsChanged(object? sender = null, NotifyCollectionChangedEventArgs? args = null)
    {
        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(WarningCount));
        OnPropertyChanged(nameof(HasDiagnostics));
        OnPropertyChanged(nameof(HasNoDiagnostics));
    }

    private void OnDocumentPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName is nameof(EditorDocumentViewModel.DocumentName)
            or nameof(EditorDocumentViewModel.DocumentServerName)
            or nameof(EditorDocumentViewModel.FilePath))
        {
            OnPropertyChanged(nameof(BreadcrumbDisplay));
            OnPropertyChanged(nameof(FilePath));
            OnPropertyChanged(nameof(DocumentName));
            OnPropertyChanged(nameof(DocumentServerName));
        }

        if (args.PropertyName == nameof(EditorDocumentViewModel.IsDirty))
            OnPropertyChanged(nameof(IsDirty));

        if (args.PropertyName == nameof(EditorDocumentViewModel.RamCost))
            RefreshHostRamState();
    }

    partial void OnFindTextChanged(string value)
    {
        OnPropertyChanged(nameof(CanSearch));
        FindNextCommand.NotifyCanExecuteChanged();
        FindPreviousCommand.NotifyCanExecuteChanged();
        ReplaceCurrentCommand.NotifyCanExecuteChanged();
        ReplaceAllCommand.NotifyCanExecuteChanged();
    }

    partial void OnCanUndoChanged(bool value) => UndoCommand.NotifyCanExecuteChanged();

    partial void OnCanRedoChanged(bool value) => RedoCommand.NotifyCanExecuteChanged();

    private void ResetEditorState()
    {
        FindText = string.Empty;
        ReplaceText = string.Empty;
        SearchStatus = string.Empty;
        CanUndo = false;
        CanRedo = false;
    }

    private void InvokeOnUiThread(Action action)
    {
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            dispatcher.BeginInvoke(action);
            return;
        }

        action();
    }

    private static int CountLines(string text) => text.Count(character => character == '\n') + 1;
}

public enum EditorSearchAction
{
    FindNext,
    FindPrevious,
    ReplaceCurrent,
    ReplaceAll
}
