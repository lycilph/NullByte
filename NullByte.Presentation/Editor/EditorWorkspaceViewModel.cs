using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;
using NullByte.Scripting;
using NullByte.Scripting.Language;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.Editor;

public sealed record EditorDefinitionTarget(EditorDocumentViewModel Document, int Line, int Column);

public sealed partial class EditorWorkspaceViewModel : ObservableObject, IDisposable
{
    private sealed record ShellState(
        IGame Runtime,
        string Hostname,
        string Directory,
        bool FilesManage,
        bool ScriptsExecute);

    private enum FileEventKind
    {
        Created,
        Changed,
        Deleted
    }

    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly IEditorScriptService scripts;
    private readonly IEditorDialogs dialogs;
    private readonly IScriptLanguageService language;
    private readonly ScriptIncludeSnapshotProvider includeSnapshots = new();
    private readonly bool ownsLanguage;
    private readonly ViewProjection shellProjection;
    private readonly IDisposable eventSubscription;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Dictionary<EditorDocumentViewModel, CancellationTokenSource> measurementCancellations = [];
    private readonly HashSet<string> pendingSaveSnapshots = new(StringComparer.Ordinal);
    private readonly Dictionary<EditorDocumentViewModel, long> scheduledMeasurements = [];
    private readonly Dictionary<ServerId, (double UsedGb, double TotalGb)> serverRam = [];
    private readonly TimeSpan measurementDebounce;
    private readonly TimeSpan measurementPendingDelay;

    private IGame activeRuntime;
    private IGame? observedRuntime;
    private IGame? observedInfoRuntime;
    private string observedHostname = string.Empty;
    private string currentHostname = string.Empty;
    private string currentDirectory = string.Empty;
    private ServerId currentServerId;
    private ServerId? observedServerId;
    private string? lastMeasurementKey;
    private int untitledCounter;
    private long eventGeneration;
    private bool filesManage;
    private bool scriptsExecute;
    private bool disposed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BreadcrumbDisplay))]
    public partial string CurrentServer { get; private set; } = "home";

    [ObservableProperty]
    public partial string RamUsageDisplay { get; private set; } = "—";

    [ObservableProperty]
    public partial string RamPercentDisplay { get; private set; } = "0%";

    [ObservableProperty]
    public partial double RamPercent { get; private set; }

    [ObservableProperty]
    public partial string RamPillTooltip { get; private set; } = "RAM usage unavailable.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRunActive))]
    public partial bool IsRunRamExceeded { get; private set; }

    [ObservableProperty]
    public partial string RunToolTipText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string PageStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool PageStatusIsError { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSaveActive))]
    [NotifyPropertyChangedFor(nameof(CanRunActive))]
    [NotifyPropertyChangedFor(nameof(CanEditRunSettings))]
    [NotifyPropertyChangedFor(nameof(CanSaveAsActive))]
    public partial bool IsBlocked { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveDocument))]
    [NotifyPropertyChangedFor(nameof(BreadcrumbDisplay))]
    [NotifyPropertyChangedFor(nameof(ProblemsCount))]
    [NotifyPropertyChangedFor(nameof(CanSaveActive))]
    [NotifyPropertyChangedFor(nameof(CanRunActive))]
    [NotifyPropertyChangedFor(nameof(CanEditRunSettings))]
    [NotifyPropertyChangedFor(nameof(CanSaveAsActive))]
    [NotifyPropertyChangedFor(nameof(ScriptMemoryTitle))]
    [NotifyPropertyChangedFor(nameof(RunArgumentsLabel))]
    [NotifyPropertyChangedFor(nameof(ActiveDocumentCaretDisplay))]
    public partial EditorDocumentViewModel? ActiveDocument { get; set; }

    [ObservableProperty]
    public partial bool IsSaveAsOpen { get; set; }

    [ObservableProperty]
    public partial string SaveAsPath { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBottomPanelExpanded))]
    public partial bool IsBottomPanelCollapsed { get; set; }

    public bool IsBottomPanelExpanded => !IsBottomPanelCollapsed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProblems))]
    [NotifyPropertyChangedFor(nameof(ProblemsTitle))]
    public partial bool ShowProblemsTab { get; set; } = true;

    [ObservableProperty]
    public partial string ExplorerStatus { get; set; } = string.Empty;

    public ObservableCollection<EditorDocumentViewModel> Documents { get; } = [];

    public ObservableCollection<string> OutputLines { get; } = [];

    public EditorExplorerViewModel Explorer { get; }

    public bool HasActiveDocument => ActiveDocument is not null;

    public bool HasProblems => ActiveDocument?.Diagnostics.Count > 0;

    public string BreadcrumbDisplay => ActiveDocument is { } document
        ? document.IsUntitled
            ? $"{document.Hostname} › {document.FileName}"
            : $"{document.Hostname} › /{document.Path}"
        : CurrentServer;

    public int ProblemsCount => ActiveDocument?.Diagnostics.Count ?? 0;

    public string ProblemsTitle => $"Problems {ActiveDocument?.Diagnostics.Count ?? 0}";

    public string ScriptMemoryTitle => ActiveDocument is { IsScript: true } ? "Script Memory" : "Script Memory";

    public string RunArgumentsLabel => "Arguments";

    public string ActiveDocumentCaretDisplay => ActiveDocument?.CaretDisplay ?? string.Empty;

    public bool CanSaveActive =>
        ActiveDocument is { IsDetached: false, IsIdentified: true, IsDeleted: false } &&
        filesManage &&
        !IsBlocked;

    public bool CanSaveAsActive => ActiveDocument is not null && filesManage && !IsBlocked;

    public bool CanEditRunSettings =>
        ActiveDocument is { IsScript: true, IsIdentified: true, IsDetached: false } &&
        scriptsExecute &&
        !IsBlocked;

    public bool CanRunActive =>
        CanEditRunSettings &&
        (ActiveDocument?.RunningPid is not null || !IsRunRamExceeded);

    public bool HasDirtyDocuments => Documents.Any(document => document.IsDirty);

    public int DirtyDocumentCount => Documents.Count(document => document.IsDirty);

    public event Action<EditorDocumentViewModel, int, int>? CaretNavigationRequested;

    public EditorWorkspaceViewModel(
        IGame game,
        IDispatcher dispatcher,
        IEditorScriptService? scripts = null,
        IEditorDialogs? dialogs = null,
        Action? backRequested = null,
        Action? settingsRequested = null,
        TimeSpan? measurementDebounce = null,
        IScriptLanguageService? language = null,
        TimeSpan? measurementPendingDelay = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);
        this.game = game;
        this.dispatcher = dispatcher;
        this.scripts = scripts ?? new NullEditorScriptService();
        this.dialogs = dialogs ?? new DenyEditorDialogs();
        this.measurementDebounce = measurementDebounce ?? TimeSpan.FromMilliseconds(300);
        var pendingDelay = measurementPendingDelay ?? TimeSpan.FromMilliseconds(150);
        this.measurementPendingDelay = pendingDelay > TimeSpan.Zero ? pendingDelay : TimeSpan.Zero;
        ownsLanguage = language is null;
        this.language = language ?? new ScriptLanguageService();
        activeRuntime = ActiveRuntime();
        Explorer = new EditorExplorerViewModel(
            game,
            dispatcher,
            node => _ = OpenExplorerNodeAsync(node));

        BackCommand = new RelayCommand(() => backRequested?.Invoke());
        OpenSettingsCommand = new RelayCommand(() => settingsRequested?.Invoke());

        this.scripts.ProcessTerminated += OnScriptProcessTerminated;
        shellProjection = ViewProjection.Bind(
            game,
            dispatcher,
            view => new ShellState(
                (game as IGameSession)?.Active ?? game,
                view.Player.CurrentServer,
                view.Player.CurrentDirectory,
                view.Unlocks.Unlocked.Contains(UnlockIds.FilesManage),
                view.Unlocks.Unlocked.Contains(UnlockIds.ScriptsExecute)),
            ApplyShell);
        eventSubscription = game.Events.Subscribe(OnGameEvent);
    }

    public RelayCommand BackCommand { get; }

    public RelayCommand OpenSettingsCommand { get; }

    partial void OnActiveDocumentChanged(EditorDocumentViewModel? value)
    {
        RefreshRunState();
        if (value is not null)
            _ = RefreshActiveDocumentRamAsync(value);
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        lifetime.Cancel();
        foreach (var cancellation in measurementCancellations.Values)
            cancellation.Dispose();
        measurementCancellations.Clear();
        shellProjection.Dispose();
        eventSubscription.Dispose();
        scripts.ProcessTerminated -= OnScriptProcessTerminated;
        if (ownsLanguage)
            (language as IDisposable)?.Dispose();
        Explorer.Dispose();
        foreach (var document in Documents)
            DetachDocument(document);
        lifetime.Dispose();
    }

    public async Task ActivateAsync(CancellationToken cancellationToken = default)
    {
        if (disposed)
            return;
        await RefreshExplorerAsync(cancellationToken).ConfigureAwait(false);
        await RefreshServerInfoAsync(activeRuntime, currentHostname, cancellationToken).ConfigureAwait(false);
        await RefreshActiveDocumentRamAsync(ActiveDocument).ConfigureAwait(false);
        await PostAsync(() =>
        {
            if (!disposed && ActiveDocument is not null)
                _ = ScheduleMeasurementAsync(ActiveDocument, cancellationToken);
        }).ConfigureAwait(false);
    }

    [RelayCommand]
    private Task RefreshExplorer() => RefreshExplorerAsync();

    public async Task RefreshExplorerAsync(CancellationToken cancellationToken = default)
    {
        if (disposed || string.IsNullOrWhiteSpace(currentHostname))
            return;
        await Explorer.RefreshAsync(currentHostname, cancellationToken).ConfigureAwait(false);
    }

    public async Task OpenExplorerNodeAsync(EditorExplorerNodeViewModel node)
    {
        if (node.IsDirectory)
        {
            node.IsExpanded = !node.IsExpanded;
            return;
        }

        await OpenFileAsync(node.Path, createIfMissing: false, relativeToWorkingDirectory: false).ConfigureAwait(false);
    }

    public async Task OpenPathFromTerminalAsync(
        string path,
        bool createIfMissing = true,
        CancellationToken cancellationToken = default)
    {
        await OpenFileAsync(
            path,
            createIfMissing: createIfMissing,
            relativeToWorkingDirectory: true,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<EditorDocumentViewModel?> OpenFileAsync(
        string path,
        bool createIfMissing = false,
        bool relativeToWorkingDirectory = true,
        CancellationToken cancellationToken = default)
    {
        if (disposed || IsBlocked)
            return null;
        var runtime = activeRuntime;
        var host = currentHostname;
        var directory = currentDirectory;
        string normalized;
        string error;
        if (relativeToWorkingDirectory)
        {
            if (!VirtualPath.TryResolveFile(directory, path, out normalized, out error))
            {
                SetPageError(error);
                return null;
            }
        }
        else if (!VirtualPath.TryNormalizeFile(path, out normalized, out error))
        {
            SetPageError(error);
            return null;
        }

        var details = await runtime
            .QueryAsync(new GetServerDetailsQuery(host), cancellationToken)
            .ConfigureAwait(false);
        if (details is null)
        {
            Post(() =>
            {
                if (IsCurrent(runtime))
                    SetPageError($"Server '{host}' is no longer available.");
            });
            return null;
        }

        var serverId = details.ServerId;
        var existing = FindDocument(runtime, serverId, normalized);
        if (existing is not null)
        {
            Post(() =>
            {
                if (!disposed && IsCurrent(runtime) && Documents.Contains(existing))
                    ActivateDocument(existing);
            });
            return existing;
        }

        var conference = await runtime
            .QueryAsync(new GetServerFileContentQuery(serverId, normalized), cancellationToken)
            .ConfigureAwait(false);
        if (conference is null)
        {
            if (!createIfMissing)
            {
                Post(() => SetPageError($"File '/{normalized}' does not exist."));
                return null;
            }

            var created = await runtime
                .SendAsync(
                    new SaveServerFileCommand(serverId, normalized, string.Empty, CreateParents: true),
                    Actor.Ui,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!created.IsSuccess)
            {
                Post(() => SetPageError(created.Message ?? "Unable to create the file."));
                return null;
            }

            conference = await runtime
                .QueryAsync(new GetServerFileContentQuery(serverId, normalized), cancellationToken)
                .ConfigureAwait(false);
            if (conference is null)
                return null;
        }

        var document = new EditorDocumentViewModel(
            runtime,
            serverId,
            details.Hostname,
            conference.Path,
            conference.Content,
            conference.Revision,
            conference.ModifiedAt);
        Post(() =>
        {
            if (disposed || !IsCurrent(runtime) || !string.Equals(currentHostname, host, StringComparison.OrdinalIgnoreCase))
                return;
            var raced = FindDocument(runtime, serverId, normalized);
            if (raced is not null)
            {
                ActivateDocument(raced);
                return;
            }

            AttachDocument(document);
            Documents.Add(document);
            ActivateDocument(document);
            SetPageStatus($"Opened /{conference.Path}.");
        });
        return document;
    }

    public EditorDocumentViewModel NewDocument()
    {
        if (IsBlocked)
            throw new InvalidOperationException("The editor is blocked by a focused activity.");
        var name = untitledCounter == 0 ? "Untitled" : $"Untitled-{untitledCounter}";
        untitledCounter++;
        var document = new EditorDocumentViewModel(
            activeRuntime,
            currentServerId,
            currentHostname,
            null,
            string.Empty,
            default,
            DateTimeOffset.Now,
            name);
        AttachDocument(document);
        Documents.Add(document);
        ActivateDocument(document);
        SetPageStatus($"Created {name}.");
        return document;
    }

    [RelayCommand]
    private void Activate(EditorDocumentViewModel? document)
    {
        if (document is not null)
            ActivateDocument(document);
    }

    public void ActivateDocument(EditorDocumentViewModel document)
    {
        if (disposed || !Documents.Contains(document))
            return;
        ActiveDocument = document;
        foreach (var candidate in Documents)
            candidate.IsActive = ReferenceEquals(candidate, document);
        IsSaveAsOpen = false;
        SaveAsPath = string.Empty;
        lastMeasurementKey = null;
        scheduledMeasurements[document] = document.Version;
        OnPropertyChanged(nameof(ActiveDocumentCaretDisplay));
        UpdateActiveNameSelection();
        _ = ScheduleMeasurementAsync(document, CancellationToken.None);
    }

    public Task MeasureActiveAsync(CancellationToken cancellationToken = default) =>
        ActiveDocument is { } document
            ? ScheduleMeasurementAsync(document, cancellationToken)
            : Task.CompletedTask;

    [RelayCommand]
    private void NewDocumentTab() => NewDocument();

    [RelayCommand]
    private Task ShowHelp() =>
        dialogs.ShowInformationAsync(
            "Built-in editor",
            """
            Ctrl+S    Save
            Ctrl+W    Close tab
            Ctrl+F    Find
            Ctrl+H    Find and replace
            F3        Next match (Shift+F3 previous)
            Ctrl+Z/Y  Undo / redo
            Ctrl+Space Completion
            F12       Go to definition

            Run saves the script first. Plain documents are never compiled or run.
            RAM is measured from the current buffer and the origin server's includes.
            Script output stays in Workspace > Terminal; editor Output is for editor notices.
            """);

    [RelayCommand]
    private Task SaveActive() => SaveAsync();

    public async Task SaveAsync()
    {
        if (IsBlocked)
            return;
        if (ActiveDocument is { } document)
            await SaveInPlaceAsync(document).ConfigureAwait(false);
    }

    public async Task SaveDocumentAsync(EditorDocumentViewModel document)
    {
        if (ReferenceEquals(document, ActiveDocument))
            await SaveInPlaceAsync(document).ConfigureAwait(false);
    }

    public void BeginSaveAs(EditorDocumentViewModel? document = null)
    {
        document ??= ActiveDocument;
        if (document is null || !filesManage || IsBlocked)
            return;
        ActiveDocument = document;
        IsSaveAsOpen = true;
        SaveAsPath = document.Path ?? SuggestedPath(document);
    }

    [RelayCommand]
    private void SaveAs() => BeginSaveAs();

    public void CancelSaveAs()
    {
        IsSaveAsOpen = false;
        SaveAsPath = string.Empty;
    }

    [RelayCommand]
    private void CancelSaveAsInput() => CancelSaveAs();

    public async Task ConfirmSaveAsAsync()
    {
        if (ActiveDocument is not { } document || !IsSaveAsOpen || IsBlocked)
            return;
        var runtime = activeRuntime;
        var host = currentHostname;
        var directory = currentDirectory;
        if (!VirtualPath.TryResolveFile(directory, SaveAsPath, out var normalized, out var error))
        {
            SetPageError(error);
            return;
        }

        var details = await runtime
            .QueryAsync(new GetServerDetailsQuery(host), CancellationToken.None)
            .ConfigureAwait(false);
        if (details is null)
        {
            Post(() => SetPageError($"Server '{host}' is no longer available."));
            return;
        }

        var duplicate = Documents.FirstOrDefault(candidate =>
            !ReferenceEquals(candidate, document) &&
            !candidate.IsDetached &&
            candidate.IsIdentified &&
            ReferenceEquals(candidate.Runtime, runtime) &&
            candidate.ServerId == details.ServerId &&
            string.Equals(candidate.Path, normalized, StringComparison.Ordinal));
        if (duplicate is not null)
        {
            SetPageError($"/{normalized} is already open in another tab. Close it before saving here.");
            return;
        }

        var snapshot = document.Text;
        pendingSaveSnapshots.Add(snapshot);
        var result = await runtime
            .SendAsync(
                new SaveServerFileCommand(details.ServerId, normalized, snapshot, CreateParents: true),
                Actor.Ui,
                CancellationToken.None)
            .ConfigureAwait(false);
        pendingSaveSnapshots.Remove(snapshot);
        Post(() =>
        {
            if (disposed || !IsCurrent(runtime) || !Documents.Contains(document))
                return;
            if (!result.IsSuccess)
            {
                document.SetStatus(result.Message ?? "Unable to save the file.", true);
                SetPageError(result.Message ?? "Unable to save the file.");
                AppendOutput($"Save As failed for /{normalized}: {result.Message}");
                return;
            }

            document.AdoptIdentity(
                runtime,
                details.ServerId,
                result.Value!.Hostname,
                result.Value.Path,
                snapshot,
                result.Value.Revision,
                result.Value.ModifiedAt);
            document.SetStatus($"Saved /{result.Value.Path}.");
            IsSaveAsOpen = false;
            SaveAsPath = string.Empty;
            SetPageStatus($"Saved /{result.Value.Path} on {result.Value.Hostname}.");
            AppendOutput($"Saved /{result.Value.Path} on {result.Value.Hostname}.");
            NotifyDocumentStateChanged();
            _ = RefreshExplorerAsync();
            _ = RefreshServerInfoAsync(runtime, currentHostname, CancellationToken.None);
            _ = ScheduleMeasurementAsync(document, CancellationToken.None);
        });
    }

    [RelayCommand]
    private Task ConfirmSaveAs() => ConfirmSaveAsAsync();

    public async Task UpdateRevisionFromDiskAsync(EditorDocumentViewModel document)
    {
        if (document.IsUntitled || document.IsDetached)
            return;
        var runtime = document.Runtime;
        var path = document.Path!;
        var query = await runtime
            .QueryAsync(new GetServerFileContentQuery(document.ServerId, path), CancellationToken.None)
            .ConfigureAwait(false);
        Post(() =>
        {
            if (disposed || !IsCurrent(runtime) || !Documents.Contains(document))
                return;
            if (query is null)
            {
                document.MarkExternalDeletion();
                document.SetStatus("The file was deleted outside the editor.", true);
                return;
            }

            if (!document.IsDirty)
            {
                document.ReloadContent(query.Content, query.Revision, query.ModifiedAt);
                _ = ScheduleMeasurementAsync(document, CancellationToken.None);
                return;
            }

            if (string.Equals(document.SavedText, query.Content, StringComparison.Ordinal))
            {
                document.MarkSaved(document.SavedText, query.Revision, query.ModifiedAt);
                return;
            }

            document.MarkExternalChange();
            document.SetStatus("The file changed on disk. Reload it or continue editing; Save is guarded.", true);
            AppendOutput($"/{path} changed outside the editor.");
        });
    }

    public async Task ReloadDocumentAsync(EditorDocumentViewModel? document = null)
    {
        document ??= ActiveDocument;
        if (document is null || document.IsDetached || document.IsUntitled)
            return;
        if (document.IsDirty && !await ConfirmAsync(
                "Reload file",
                $"Discard unsaved changes in {document.TabTitle} and reload from disk?",
                "Reload",
                "Cancel"))
        {
            return;
        }

        await UpdateRevisionFromDiskAsync(document).ConfigureAwait(false);
    }

    [RelayCommand]
    private Task ReloadActive() => ReloadDocumentAsync();

    public async Task CloseDocumentAsync(EditorDocumentViewModel document)
    {
        if (!Documents.Contains(document))
            return;
        if (document.IsDirty)
        {
            var confirmed = await ConfirmAsync(
                "Close unsaved document",
                $"Discard unsaved changes in {document.TabTitle}?",
                "Discard",
                "Cancel");
            if (!confirmed)
                return;
        }

        await PostAsync(() =>
        {
            if (disposed || !Documents.Contains(document))
                return;
            var index = Documents.IndexOf(document);
            Documents.RemoveAt(index);
            DetachDocument(document);
            if (ReferenceEquals(ActiveDocument, document))
            {
                var next = Documents.Count == 0
                    ? null
                    : Documents[Math.Min(index, Documents.Count - 1)];
                ActiveDocument = next;
                if (next is not null)
                    ActivateDocument(next);
            }

            OnPropertyChanged(nameof(HasDirtyDocuments));
            OnPropertyChanged(nameof(DirtyDocumentCount));
            NotifyDocumentStateChanged();
        }).ConfigureAwait(false);
    }

    [RelayCommand]
    private Task CloseDocument(EditorDocumentViewModel? document) =>
        document is null ? Task.CompletedTask : CloseDocumentAsync(document);

    public async Task RunOrStopAsync(CancellationToken cancellationToken = default)
    {
        var document = ActiveDocument;
        if (IsBlocked || document is null || document.IsDetached || !document.IsScript)
            return;

        if (document.RunningPid is { } pid)
        {
            await StopDocumentAsync(document, pid, cancellationToken).ConfigureAwait(false);
            return;
        }

        if (IsRunRamExceeded)
        {
            SetPageError(RunToolTipText);
            return;
        }

        if (!scriptsExecute)
        {
            SetPageError("Running scripts requires the 'scripts.execute' capability.");
            return;
        }

        if (!document.TryGetRunThreads(out var threads))
        {
            SetPageError("Run threads must be a positive integer.");
            return;
        }

        if (document.IsUntitled || document.IsDirty)
        {
            if (document.IsUntitled)
            {
                BeginSaveAs(document);
                SetPageStatus("Save the new script before running it.");
                return;
            }

            var snapshot = document.Text;
            var saved = await SaveInPlaceCoreAsync(document, snapshot, cancellationToken).ConfigureAwait(false);
            if (!saved)
                return;
            if (!string.Equals(document.Text, snapshot, StringComparison.Ordinal))
            {
                Post(() => SetPageError("The buffer changed while saving; the script was not started."));
                return;
            }
        }

        var runtime = document.Runtime;
        if (document.IsDetached || !IsCurrent(runtime))
        {
            Post(() => SetPageError("The game session changed. Save the script with Save As before running it."));
            return;
        }

        var host = document.Hostname;
        var path = document.Path!;
        var args = document.ParseRunArguments();
        var result = await scripts
            .StartAsync(host, path, args, threads, cancellationToken)
            .ConfigureAwait(false);
        Post(() =>
        {
            if (disposed || !Documents.Contains(document))
                return;
            if (!result.Succeeded)
            {
                document.SetDiagnostics(result.Diagnostics);
                document.SetStatus(result.FailureMessage ?? "Unable to start the script.", true);
                ShowProblemsTab = true;
                AppendOutput($"Run failed for /{path}: {result.FailureMessage}");
                SetPageError(result.FailureMessage ?? "Unable to start the script.");
                return;
            }

            document.RunningPid = result.Pid;
            document.SetDiagnostics(result.Diagnostics);
            document.SetStatus($"Running /{path} (PID {result.Pid}).");
            AppendOutput($"Running /{path} (PID {result.Pid}, {threads} thread{(threads == 1 ? "" : "s")}).");
            SetPageStatus($"Running /{path} (PID {result.Pid}).");
            _ = RefreshServerInfoAsync(activeRuntime, currentHostname, CancellationToken.None);
            _ = RefreshActiveDocumentRamAsync(document);
            NotifyDocumentStateChanged();
        });
    }

    [RelayCommand]
    private Task RunOrStop() => RunOrStopAsync();

    [RelayCommand]
    private void DecreaseThreads() => AdjustThreads(-1);

    [RelayCommand]
    private void IncreaseThreads() => AdjustThreads(1);

    private void AdjustThreads(int delta)
    {
        if (ActiveDocument is not { } document)
            return;
        var current = document.TryGetRunThreads(out var parsed) ? parsed : 1;
        document.RunThreadsText = Math.Clamp(current + delta, 1, 999).ToString(CultureInfo.InvariantCulture);
    }

    private async Task StopDocumentAsync(
        EditorDocumentViewModel document,
        int pid,
        CancellationToken cancellationToken)
    {
        var killed = await scripts.KillAsync(pid, cancellationToken).ConfigureAwait(false);
        Post(() =>
        {
            if (disposed || !Documents.Contains(document))
                return;
            if (!killed)
            {
                SetPageError($"Unable to stop script process {pid}.");
                return;
            }

            AppendOutput($"Stopped script process {pid}.");
            SetPageStatus($"Stopped script process {pid}.");
        });
    }

    [RelayCommand]
    private void ToggleBottomPanel() => IsBottomPanelCollapsed = !IsBottomPanelCollapsed;

    [RelayCommand]
    private void CollapseBottomPanel() => IsBottomPanelCollapsed = true;

    [RelayCommand]
    private void ShowProblems() => ShowProblemsTab = true;

    [RelayCommand]
    private void ShowOutput() => ShowProblemsTab = false;

    [RelayCommand]
    private void ClearOutput() => OutputLines.Clear();

    [RelayCommand]
    private Task NavigateDiagnostic(EditorDiagnosticItem? diagnostic) =>
        diagnostic is null ? Task.CompletedTask : NavigateToDiagnosticAsync(diagnostic);

    public async Task NavigateToDiagnosticAsync(EditorDiagnosticItem diagnostic)
    {
        if (ActiveDocument is { } active &&
            (string.Equals(diagnostic.File, active.Path, StringComparison.Ordinal) ||
             string.Equals(diagnostic.File, active.FileName, StringComparison.Ordinal)))
        {
            RequestNavigation(active, diagnostic.Line, diagnostic.Column);
            return;
        }

        var existing = Documents.FirstOrDefault(document =>
            !document.IsDetached &&
            string.Equals(document.Path, diagnostic.File, StringComparison.Ordinal));
        if (existing is not null)
        {
            ActivateDocument(existing);
            RequestNavigation(existing, diagnostic.Line, diagnostic.Column);
            return;
        }

        var opened = await OpenFileAsync(
            diagnostic.File,
            createIfMissing: false,
            relativeToWorkingDirectory: false).ConfigureAwait(false);
        if (opened is not null)
            RequestNavigation(opened, diagnostic.Line, diagnostic.Column);
    }

    public async Task<bool> ConfirmCloseForShutdownAsync()
    {
        var dirty = DirtyDocumentCount;
        if (dirty == 0)
            return true;
        return await dialogs
            .ConfirmAsync(
                "Unsaved editor changes",
                $"Unsaved changes in {dirty} document{(dirty == 1 ? "" : "s")} will be lost. Close anyway?",
                "Close anyway",
                "Cancel")
            .ConfigureAwait(false);
    }

    public void SetBlocked(bool blocked)
    {
        if (IsBlocked == blocked)
            return;
        IsBlocked = blocked;
        if (blocked)
        {
            CancelSaveAs();
            lastMeasurementKey = null;
            foreach (var document in Documents)
                document.IsMeasuring = false;
        }
        else if (ActiveDocument is not null)
        {
            _ = ScheduleMeasurementAsync(ActiveDocument, CancellationToken.None);
        }

        NotifyDocumentStateChanged();
    }

    public void ClearTransientStateOnEnter()
    {
        PageStatus = string.Empty;
        PageStatusIsError = false;
    }

    private async Task<bool> SaveInPlaceAsync(EditorDocumentViewModel document)
    {
        if (!CanSaveDocument(document, out var reason))
        {
            Post(() =>
            {
                document.SetStatus(reason, true);
                SetPageError(reason);
            });
            return false;
        }

        return await SaveInPlaceCoreAsync(document, document.Text, CancellationToken.None).ConfigureAwait(false);
    }

    private async Task<bool> SaveInPlaceCoreAsync(
        EditorDocumentViewModel document,
        string snapshot,
        CancellationToken cancellationToken)
    {
        if (!CanSaveDocument(document, out var reason))
        {
            Post(() => SetPageError(reason));
            return false;
        }

        var runtime = document.Runtime;
        var origin = document.ServerId;
        var path = document.Path!;
        var expected = document.Revision;
        pendingSaveSnapshots.Add(snapshot);
        var result = await runtime
            .SendAsync(
                new SaveServerFileCommand(origin, path, snapshot, expected, CreateParents: false),
                Actor.Ui,
                cancellationToken)
            .ConfigureAwait(false);
        pendingSaveSnapshots.Remove(snapshot);
        Post(() =>
        {
            if (disposed || !IsCurrent(runtime) || !Documents.Contains(document))
                return;
            if (!result.IsSuccess)
            {
                document.SetStatus(result.Message ?? "Unable to save the file.", true);
                SetPageError(result.Message ?? "Unable to save the file.");
                AppendOutput($"Save failed for /{path}: {result.Message}");
                return;
            }

            var value = result.Value!;
            document.UpdateServerName(value.Hostname);
            document.MarkSaved(snapshot, value.Revision, value.ModifiedAt);
            document.SetStatus($"Saved /{path}.");
            SetPageStatus($"Saved /{path} on {value.Hostname}.");
            AppendOutput($"Saved /{path} on {value.Hostname}.");
            NotifyDocumentStateChanged();
            _ = RefreshExplorerAsync();
            _ = RefreshServerInfoAsync(runtime, currentHostname, CancellationToken.None);
            _ = ScheduleMeasurementAsync(document, CancellationToken.None);
        });
        return result.IsSuccess;
    }

    private bool CanSaveDocument(EditorDocumentViewModel document, out string reason)
    {
        if (IsBlocked)
        {
            reason = "The editor is blocked by a focused activity.";
            return false;
        }
        if (!filesManage)
        {
            reason = "Saving files requires the 'files.manage' capability.";
            return false;
        }
        if (document.IsDetached)
        {
            reason = "This document belongs to a previous session. Use Save As.";
            return false;
        }
        if (!document.IsIdentified)
        {
            reason = "This document has no file path. Use Save As.";
            return false;
        }
        if (document.IsDeleted)
        {
            reason = "The file was deleted outside the editor. Use Save As.";
            return false;
        }
        if (!ReferenceEquals(document.Runtime, activeRuntime))
        {
            reason = "The game session changed. Use Save As.";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private void ApplyShell(ShellState state)
    {
        if (disposed)
            return;
        var runtimeChanged = observedRuntime is not null && !ReferenceEquals(observedRuntime, state.Runtime);
        var hostChanged = !string.Equals(observedHostname, state.Hostname, StringComparison.Ordinal) ||
                          !ReferenceEquals(observedInfoRuntime, state.Runtime);
        activeRuntime = state.Runtime;
        observedRuntime = state.Runtime;
        currentHostname = state.Hostname;
        currentDirectory = state.Directory;
        filesManage = state.FilesManage;
        scriptsExecute = state.ScriptsExecute;
        CurrentServer = state.Hostname;
        if (runtimeChanged)
            HandleRuntimeReplacement(state.Runtime);
        if (hostChanged)
        {
            observedHostname = state.Hostname;
            observedInfoRuntime = state.Runtime;
            _ = RefreshServerInfoAsync(state.Runtime, state.Hostname, CancellationToken.None);
            _ = RefreshExplorerAsync();
        }

        NotifyDocumentStateChanged();
    }

    private void HandleRuntimeReplacement(IGame runtime)
    {
        eventGeneration++;
        IsSaveAsOpen = false;
        SaveAsPath = string.Empty;
        foreach (var cancellation in measurementCancellations.Values)
        {
            cancellation.Cancel();
            cancellation.Dispose();
        }

        measurementCancellations.Clear();
        pendingSaveSnapshots.Clear();
        serverRam.Clear();
        lastMeasurementKey = null;
        foreach (var document in Documents.ToArray())
        {
            if (document.IsDetached)
                continue;
            if (document.IsDirty)
            {
                document.Detach();
            }
            else
            {
                Documents.Remove(document);
                DetachDocument(document);
            }
        }

        ActiveDocument = Documents.FirstOrDefault();
        if (ActiveDocument is not null)
            ActivateDocument(ActiveDocument);
        RamUsageDisplay = "—";
        RamPercentDisplay = "0%";
        RamPercent = 0;
        RamPillTooltip = "RAM usage unavailable.";
        AppendOutput("The game session changed. Clean documents were closed; unsaved documents are detached.");
        SetPageStatus("The game session changed. Unsaved documents can be saved with Save As.");
        OnPropertyChanged(nameof(HasDirtyDocuments));
        OnPropertyChanged(nameof(DirtyDocumentCount));
        NotifyDocumentStateChanged();
        _ = RefreshServerInfoAsync(runtime, currentHostname, CancellationToken.None);
    }

    private void AttachDocument(EditorDocumentViewModel document)
    {
        document.Changed += OnDocumentChanged;
    }

    private void DetachDocument(EditorDocumentViewModel document)
    {
        document.Changed -= OnDocumentChanged;
        scheduledMeasurements.Remove(document);
        document.IsMeasuring = false;
        if (measurementCancellations.Remove(document, out var cancellation))
        {
            cancellation.Cancel();
            cancellation.Dispose();
        }
    }

    private void OnDocumentChanged(EditorDocumentViewModel document)
    {
        if (disposed)
            return;
        if (document.IsActive)
        {
            OnPropertyChanged(nameof(ActiveDocument));
            OnPropertyChanged(nameof(BreadcrumbDisplay));
            OnPropertyChanged(nameof(HasProblems));
            OnPropertyChanged(nameof(ProblemsCount));
            OnPropertyChanged(nameof(ProblemsTitle));
            OnPropertyChanged(nameof(ActiveDocumentCaretDisplay));
            NotifyDocumentStateChanged();
            if (scheduledMeasurements.GetValueOrDefault(document) != document.Version)
            {
                scheduledMeasurements[document] = document.Version;
                _ = ScheduleMeasurementAsync(document, CancellationToken.None);
            }
        }

        OnPropertyChanged(nameof(HasDirtyDocuments));
        OnPropertyChanged(nameof(DirtyDocumentCount));
    }

    private async Task ScheduleMeasurementAsync(
        EditorDocumentViewModel document,
        CancellationToken cancellationToken)
    {
        if (disposed || document.IsDetached || !document.IsScript || document.IsUntitled || IsBlocked)
        {
            document.ClearMeasurement(document.IsDetached ? "Previous session document" : "Not a script");
            OnPropertyChanged(nameof(ProblemsTitle));
            return;
        }

        var version = document.Version;
        var key = $"{RuntimeIdentity(document.Runtime)}|{document.ServerId}|{document.Path}|{version}";
        scheduledMeasurements[document] = version;
        if (string.Equals(lastMeasurementKey, key, StringComparison.Ordinal))
            return;
        if (measurementCancellations.Remove(document, out var previous))
        {
            previous.Cancel();
            previous.Dispose();
        }

        var linked = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, cancellationToken);
        measurementCancellations[document] = linked;
        var token = linked.Token;
        var runtime = document.Runtime;
        _ = ShowMeasurementPendingAsync(document, linked, version, token);
        try
        {
            if (measurementDebounce > TimeSpan.Zero)
                await Task.Delay(measurementDebounce, token).ConfigureAwait(false);
            if (token.IsCancellationRequested || discarded())
                return;
            var source = document.Text;
            var measured = await scripts
                .MeasureRamAsync(document.Hostname, document.Path!, source, token)
                .ConfigureAwait(false);
            Post(() =>
            {
                if (disposed || token.IsCancellationRequested || discarded())
                    return;
                if (IsBlocked || document.Version != version || !Documents.Contains(document))
                    return;
                lastMeasurementKey = key;
                document.SetMeasurement(measured);
                if (!measured.Succeeded)
                {
                    ShowProblemsTab = true;
                    AppendOutput($"RAM measurement failed for /{document.Path}: {measured.FailureMessage}");
                }
                OnPropertyChanged(nameof(ProblemsTitle));
                OnPropertyChanged(nameof(HasProblems));
                NotifyDocumentStateChanged();
            });
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (measurementCancellations.TryGetValue(document, out var current) && ReferenceEquals(current, linked))
                measurementCancellations.Remove(document);
            linked.Dispose();
        }

        bool discarded() => !IsCurrent(runtime) || !Documents.Contains(document) || document.IsDetached;

        void Post(Action action) => dispatcher.Post(action);
    }

    private async Task ShowMeasurementPendingAsync(
        EditorDocumentViewModel document,
        CancellationTokenSource measurement,
        long version,
        CancellationToken token)
    {
        try
        {
            if (measurementPendingDelay > TimeSpan.Zero)
                await Task.Delay(measurementPendingDelay, token).ConfigureAwait(false);
            if (token.IsCancellationRequested || disposed || IsBlocked)
                return;
            dispatcher.Post(() =>
            {
                if (disposed || token.IsCancellationRequested || IsBlocked || document.IsDetached)
                    return;
                if (document.Version != version || !Documents.Contains(document))
                    return;
                if (!measurementCancellations.TryGetValue(document, out var current) ||
                    !ReferenceEquals(current, measurement))
                {
                    return;
                }

                document.IsMeasuring = true;
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task RefreshServerInfoAsync(
        IGame runtime,
        string hostname,
        CancellationToken cancellationToken)
    {
        if (disposed || string.IsNullOrWhiteSpace(hostname))
            return;
        try
        {
            var details = await runtime
                .QueryAsync(new GetServerDetailsQuery(hostname), cancellationToken)
                .ConfigureAwait(false);
            if (details is null)
            {
                Post(() =>
                {
                    if (!IsCurrent(runtime) || disposed)
                        return;
                    RamUsageDisplay = "—";
                    RamPercentDisplay = "0%";
                    RamPercent = 0;
                    RamPillTooltip = $"Server '{hostname}' is unavailable.";
                });
                return;
            }

            var used = await runtime
                .QueryAsync(new GetServerUsedRamQuery(details.ServerId), cancellationToken)
                .ConfigureAwait(false);
            var processes = scripts.ProcessesRunning(hostname);
            Post(() =>
            {
                if (disposed || !IsCurrent(runtime) || !string.Equals(currentHostname, hostname, StringComparison.OrdinalIgnoreCase))
                    return;
                currentServerId = details.ServerId;
                observedServerId = details.ServerId;
                var total = details.RamGb;
                var percent = total > 0 ? Math.Clamp(used / total * 100d, 0d, 100d) : 0d;
                RamUsageDisplay = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{used:0.0} / {total:0.0} GB");
                RamPercent = percent;
                RamPercentDisplay = string.Create(CultureInfo.InvariantCulture, $"{percent:0}%");
                RamPillTooltip = BuildRamPillTooltip(used, total, details.Hostname, processes);
                serverRam[details.ServerId] = (used, total);
                RefreshRunState();
                foreach (var document in Documents.Where(document => document.ServerId == details.ServerId))
                    document.UpdateServerName(details.Hostname);
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception)
        {
        }
    }

    private async Task RefreshActiveDocumentRamAsync(EditorDocumentViewModel? document)
    {
        if (disposed || document is null || document.IsDetached || document.IsUntitled || !document.IsScript)
            return;
        var runtime = document.Runtime;
        if (!IsCurrent(runtime))
            return;
        var serverId = document.ServerId;
        var hostname = document.Hostname;
        try
        {
            var details = await runtime
                .QueryAsync(new GetServerDetailsQuery(hostname), CancellationToken.None)
                .ConfigureAwait(false);
            if (details is null)
                return;
            var used = await runtime
                .QueryAsync(new GetServerUsedRamQuery(serverId), CancellationToken.None)
                .ConfigureAwait(false);
            Post(() =>
            {
                if (disposed || !IsCurrent(runtime))
                    return;
                serverRam[serverId] = (used, details.RamGb);
                RefreshRunState();
            });
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    private void RefreshRunState()
    {
        var document = ActiveDocument;
        var exceeded = false;
        var tooltip = string.Empty;
        if (document is not null)
        {
            if (document.IsDetached)
            {
                tooltip = "Save this document into the current game before running";
            }
            else if (!document.IsScript || !document.IsIdentified)
            {
                tooltip = "Only .cs/.cx scripts can be run";
            }
            else if (IsBlocked)
            {
                tooltip = "The editor is blocked by a focused activity";
            }
            else if (!scriptsExecute)
            {
                tooltip = "Running scripts requires the 'scripts.execute' capability.";
            }
            else if (document.RunningPid is null &&
                     document.RequiredRunRamGb is { } required &&
                     serverRam.TryGetValue(document.ServerId, out var server))
            {
                var available = Math.Max(0d, server.TotalGb - server.UsedGb);
                if (required > available + 0.000001d)
                {
                    exceeded = true;
                    tooltip = string.Create(
                        CultureInfo.InvariantCulture,
                        $"Not enough RAM on {document.Hostname}: needs {required:N2} GB, {available:N2} GB available.");
                }
            }
        }

        IsRunRamExceeded = exceeded;
        RunToolTipText = tooltip;
        OnPropertyChanged(nameof(CanRunActive));
        OnPropertyChanged(nameof(CanEditRunSettings));
    }

    private static string BuildRamPillTooltip(
        double usedGb,
        double totalGb,
        string hostname,
        IReadOnlyList<ScriptProcessInfo> processes)
    {
        var lines = new List<string>
        {
            string.Create(
                CultureInfo.InvariantCulture,
                $"Used: {usedGb:N2} GB of {totalGb:N2} GB{(hostname.Length > 0 ? $" on {hostname}" : string.Empty)}")
        };
        foreach (var process in processes.OrderBy(process => process.Filename, StringComparer.Ordinal))
        {
            lines.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"\u2022 {process.Filename} ({process.Threads} thread(s)) \u2014 {process.RamCost:N2} GB"));
        }

        if (processes.Count == 0)
            lines.Add("No scripts running.");
        lines.Add(string.Create(CultureInfo.InvariantCulture, $"Available: {Math.Max(0d, totalGb - usedGb):N2} GB"));
        return string.Join("\n", lines);
    }

    private async Task HandleFileEventAsync(
        IGame runtime,
        GameEvent gameEvent,
        long generation)
    {
        if (disposed || generation != eventGeneration || !IsCurrent(runtime))
            return;

        string? hostname = null;
        string? path = null;
        FileEventKind kind = FileEventKind.Changed;
        switch (gameEvent)
        {
            case FileCreated created:
                hostname = created.Hostname;
                path = created.Path;
                kind = FileEventKind.Created;
                break;
            case FileModified modified:
                hostname = modified.Hostname;
                path = modified.Path;
                break;
            case FileDeleted deleted:
                hostname = deleted.Hostname;
                path = deleted.Path;
                kind = FileEventKind.Deleted;
                break;
            case WorkingDirectoryChanged:
                Post(() =>
                {
                    if (!disposed && generation == eventGeneration)
                        _ = RefreshExplorerAsync();
                });
                return;
        }

        if (hostname is null || path is null)
            return;
        if (string.Equals(hostname, currentHostname, StringComparison.OrdinalIgnoreCase))
        {
            Post(() =>
            {
                if (!disposed && generation == eventGeneration)
                    _ = RefreshExplorerAsync();
            });
        }

        var candidates = Documents
            .Where(document => !document.IsDetached &&
                               document.IsIdentified &&
                               ReferenceEquals(document.Runtime, runtime) &&
                               string.Equals(document.Hostname, hostname, StringComparison.OrdinalIgnoreCase) &&
                               (string.Equals(document.Path, path, StringComparison.Ordinal) ||
                                (document.Path is not null &&
                                 document.Path.StartsWith(path + "/", StringComparison.Ordinal))))
            .ToArray();
        foreach (var document in candidates)
        {
            if (kind == FileEventKind.Deleted && string.Equals(document.Path, path, StringComparison.Ordinal))
            {
                Post(() =>
                {
                    if (!disposed && generation == eventGeneration && Documents.Contains(document))
                    {
                        document.MarkExternalDeletion();
                        document.SetStatus("The file was deleted outside the editor. Use Save As or reload.", true);
                    }
                });
                continue;
            }

            if (document.IsUntitled || document.Path is null)
                continue;
            var query = await runtime
                .QueryAsync(new GetServerFileContentQuery(document.ServerId, document.Path), CancellationToken.None)
                .ConfigureAwait(false);
            Post(() =>
            {
                if (disposed || generation != eventGeneration || !IsCurrent(runtime) || !Documents.Contains(document))
                    return;
                if (query is null)
                {
                    document.MarkExternalDeletion();
                    return;
                }
                if (pendingSaveSnapshots.Contains(query.Content))
                    return;
                if (!document.IsDirty)
                {
                    if (query.Revision != document.Revision ||
                        !string.Equals(query.Content, document.Text, StringComparison.Ordinal))
                    {
                        document.ReloadContent(query.Content, query.Revision, query.ModifiedAt);
                        _ = ScheduleMeasurementAsync(document, CancellationToken.None);
                    }
                }
                else if (!string.Equals(query.Content, document.SavedText, StringComparison.Ordinal) &&
                         query.Revision != document.Revision)
                {
                    document.MarkExternalChange();
                    document.SetStatus("The file changed on disk. Reload it or continue editing; Save is guarded.", true);
                }
                else if (query.Revision != document.Revision &&
                         string.Equals(query.Content, document.SavedText, StringComparison.Ordinal))
                {
                    document.MarkSaved(document.SavedText, query.Revision, query.ModifiedAt);
                }
            });
        }
    }

    private void OnGameEvent(GameEvent gameEvent)
    {
        var runtime = ActiveRuntime();
        var generation = Interlocked.Read(ref eventGeneration);
        dispatcher.Post(() =>
        {
            if (disposed || generation != Volatile.Read(ref eventGeneration))
                return;
            if (gameEvent is FileCreated or FileModified or FileDeleted or WorkingDirectoryChanged)
                _ = HandleFileEventAsync(runtime, gameEvent, generation);
        });
    }

    private void OnScriptProcessTerminated(ScriptProcessInfo process)
    {
        dispatcher.Post(() =>
        {
            if (disposed)
                return;
            foreach (var document in Documents.Where(document => document.RunningPid == process.Pid))
            {
                document.RunningPid = null;
                document.SetStatus(process.State == ScriptProcessState.Completed
                    ? $"Completed (PID {process.Pid})."
                    : $"Stopped (PID {process.Pid}).");
            }

            AppendOutput($"Script process {process.Pid} on {process.Hostname} terminated ({process.State}).");
            _ = RefreshServerInfoAsync(activeRuntime, currentHostname, CancellationToken.None);
            _ = RefreshActiveDocumentRamAsync(ActiveDocument);
            NotifyDocumentStateChanged();
        });
    }

    private void UpdateActiveNameSelection()
    {
        // Explorer highlighting is derived from node paths by the view; no node mutation is needed here.
    }

    private void NotifyDocumentStateChanged()
    {
        RefreshRunState();
        OnPropertyChanged(nameof(CanSaveActive));
        OnPropertyChanged(nameof(CanSaveAsActive));
        OnPropertyChanged(nameof(CanRunActive));
        OnPropertyChanged(nameof(CanEditRunSettings));
        OnPropertyChanged(nameof(HasProblems));
        OnPropertyChanged(nameof(ProblemsCount));
        OnPropertyChanged(nameof(ProblemsTitle));
        OnPropertyChanged(nameof(ScriptMemoryTitle));
        OnPropertyChanged(nameof(HasDirtyDocuments));
        OnPropertyChanged(nameof(DirtyDocumentCount));
    }

    public Task WarmUpLanguageAsync(CancellationToken cancellationToken = default) =>
        language is ScriptLanguageService roslyn
            ? roslyn.WarmUpAsync(cancellationToken)
            : Task.CompletedTask;

    public async Task<ScriptCompletionResult?> GetCompletionsAsync(
        int caretOffset,
        char? triggerCharacter,
        CancellationToken cancellationToken = default)
    {
        var request = await CreateLanguageRequestAsync(caretOffset, triggerCharacter, cancellationToken)
            .ConfigureAwait(false);
        return request is null
            ? null
            : await language.GetCompletionsAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptHoverResult?> GetHoverAsync(
        int caretOffset,
        CancellationToken cancellationToken = default)
    {
        var request = await CreateLanguageRequestAsync(caretOffset, null, cancellationToken)
            .ConfigureAwait(false);
        return request is null
            ? null
            : await language.GetHoverAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
        int caretOffset,
        CancellationToken cancellationToken = default)
    {
        var request = await CreateLanguageRequestAsync(caretOffset, null, cancellationToken)
            .ConfigureAwait(false);
        return request is null
            ? null
            : await language.GetSignatureHelpAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public async Task<EditorDefinitionTarget?> NavigateToDefinitionAsync(
        int caretOffset,
        CancellationToken cancellationToken = default)
    {
        var request = await CreateLanguageRequestAsync(caretOffset, null, cancellationToken)
            .ConfigureAwait(false);
        if (request is null)
            return null;
        var result = await language.GetDefinitionAsync(request, cancellationToken).ConfigureAwait(false);
        if (result is null)
            return null;

        var target = string.IsNullOrWhiteSpace(result.File)
            ? ActiveDocument
            : await OpenFileAsync(result.File, createIfMissing: false, relativeToWorkingDirectory: false, cancellationToken)
                .ConfigureAwait(false);
        if (target is null)
            return null;
        await PostAsync(() =>
        {
            if (disposed || !Documents.Contains(target))
                return;
            ActivateDocument(target);
            RequestNavigation(target, result.Line, result.Column);
        }).ConfigureAwait(false);
        return new EditorDefinitionTarget(target, result.Line, result.Column);
    }

    private async Task<ScriptLanguageRequest?> CreateLanguageRequestAsync(
        int caretOffset,
        char? triggerCharacter,
        CancellationToken cancellationToken)
    {
        var document = ActiveDocument;
        if (disposed ||
            IsBlocked ||
            document is null ||
            document.IsDetached ||
            document.IsUntitled ||
            !document.IsScript ||
            !ReferenceEquals(document.Runtime, activeRuntime))
        {
            return null;
        }

        var runtime = document.Runtime;
        var version = document.Version;
        var serverId = document.ServerId;
        var path = document.Path!;
        var source = document.Text;
        var openDocuments = Documents
            .Where(other =>
                !ReferenceEquals(other, document) &&
                !other.IsDetached &&
                other.IsIdentified &&
                other.IsScript &&
                ReferenceEquals(other.Runtime, runtime) &&
                other.ServerId == serverId)
            .Select(other => new ScriptSourceFile(other.Path!, other.Text))
            .ToArray();
        var includes = await includeSnapshots
            .GetIncludedSourcesAsync(
                path,
                source,
                openDocuments,
                async (includePath, token) =>
                {
                    var content = await runtime
                        .QueryAsync(new GetServerFileContentQuery(serverId, includePath), token)
                        .ConfigureAwait(false);
                    return content?.Content;
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (disposed ||
            !IsCurrent(runtime) ||
            document.Version != version ||
            document.IsDetached ||
            document.ServerId != serverId ||
            !string.Equals(document.Path, path, StringComparison.Ordinal) ||
            !ReferenceEquals(ActiveDocument, document))
        {
            return null;
        }

        return new ScriptLanguageRequest(document.Id, path, source, caretOffset, version, includes)
        {
            TriggerKind = triggerCharacter is null
                ? ScriptCompletionTriggerKind.Invoke
                : ScriptCompletionTriggerKind.Insertion,
            TriggerCharacter = triggerCharacter
        };
    }

    private void RequestNavigation(EditorDocumentViewModel document, int line, int column) =>
        CaretNavigationRequested?.Invoke(document, line, column);

    private EditorDocumentViewModel? FindDocument(IGame runtime, ServerId serverId, string path) =>
        Documents.FirstOrDefault(document =>
            !document.IsDetached &&
            ReferenceEquals(document.Runtime, runtime) &&
            document.ServerId == serverId &&
            string.Equals(document.Path, path, StringComparison.Ordinal));

    private IGame ActiveRuntime() => (game as IGameSession)?.Active ?? game;

    private bool IsCurrent(IGame runtime) =>
        ReferenceEquals(runtime, ActiveRuntime()) && ReferenceEquals(runtime, activeRuntime);

    private async Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmLabel,
        string cancelLabel) =>
        await dialogs.ConfirmAsync(title, message, confirmLabel, cancelLabel).ConfigureAwait(false);

    private void SetPageStatus(string message)
    {
        PageStatus = message;
        PageStatusIsError = false;
    }

    private void SetPageError(string message)
    {
        PageStatus = message;
        PageStatusIsError = true;
    }

    private void AppendOutput(string line)
    {
        OutputLines.Add(line);
        while (OutputLines.Count > 500)
            OutputLines.RemoveAt(0);
    }

    private string SuggestedPath(EditorDocumentViewModel document)
    {
        var name = document.FileName;
        return currentDirectory.Length == 0 ? name : currentDirectory + "/" + name;
    }

    private void Post(Action action)
    {
        if (!disposed)
            dispatcher.Post(action);
    }

    private Task PostAsync(Action action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() =>
        {
            try
            {
                action();
            }
            finally
            {
                completion.TrySetResult();
            }
        });
        return completion.Task;
    }

    private static string RuntimeIdentity(IGame runtime) =>
        runtime.GetHashCode().ToString(CultureInfo.InvariantCulture);

    private sealed class DenyEditorDialogs : IEditorDialogs
    {
        public Task<bool> ConfirmAsync(
            string title,
            string message,
            string confirmLabel,
            string cancelLabel,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task ShowInformationAsync(
            string title,
            string message,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
