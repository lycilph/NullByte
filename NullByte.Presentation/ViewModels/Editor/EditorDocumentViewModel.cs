using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Presentation.Services;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace NullByte.ViewModels.Editor;

/// <summary>RAM analysis result for one exact editor-buffer snapshot.</summary>
public sealed record EditorRamMeasurement(
    double? RamCostGb,
    IReadOnlyList<ScriptRamComponentInfo> Breakdown,
    string? FailureMessage);

/// <summary>Outcome of a save attempt on one editor document.</summary>
public enum EditorSaveOutcome
{
    Saved,
    /// <summary>The document has no in-place identity here; the caller must collect a save-as path.</summary>
    NeedsSaveAs,
    Failed,
}

/// <summary>One structured compiler/RAM diagnostic belonging to a single document (spec §8.4).</summary>
public sealed record EditorDiagnosticViewModel(
    string Text,
    string Id,
    string Severity,
    string? File,
    int Line,
    int Column,
    int EndLine,
    int EndColumn)
{
    public static EditorDiagnosticViewModel FromInfo(NullByte.Core.Scripting.ScriptDiagnosticInfo info) =>
        new(
            info.ToString(),
            info.Id,
            info.Severity.ToString(),
            info.File,
            info.Line,
            info.Column,
            info.EndLine,
            info.EndColumn);
}

/// <summary>
/// One open editor tab: document identity, buffer and dirty state.
/// Persistence goes through Core editor-file commands on the game owner thread;
/// the originating game session/server and last-observed modification timestamp
/// guard saves exactly as the former single-document editor did.
/// </summary>
public partial class EditorDocumentViewModel : ObservableObject
{
    private readonly IUserDialogService dialogs;
    private readonly IGameSession? session;
    private string savedText = string.Empty;
    private string? openedPath;
    private IGame? openedGame;

    public EditorDocumentViewModel(IUserDialogService dialogs, IGameSession? session = null)
    {
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        this.session = session;
    }

    /// <summary>Stable identity used to correlate language-service requests across tab switches.</summary>
    public string LanguageDocumentId { get; } = Guid.NewGuid().ToString("N");

    /// <summary>Monotonically increasing source-buffer version for stale completion rejection.</summary>
    public long TextVersion { get; private set; }

    /// <summary>Creates an untitled, plain (non-script) document with no path identity.</summary>
    public static EditorDocumentViewModel CreateUntitled(
        IUserDialogService dialogs, IGameSession? session, string displayName)
    {
        var document = new EditorDocumentViewModel(dialogs, session)
        {
            DocumentName = displayName,
            Path = string.Empty,
        };
        document.savedText = string.Empty;
        document.RefreshDirtyState();
        document.ModifiedText = "— (unsaved)";
        document.FileStatus = "New document.";
        return document;
    }

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    /// <summary>Display name as opened (canonical path for files, label for untitled tabs).</summary>
    [ObservableProperty]
    public partial string DocumentName { get; private set; } = "Untitled";

    /// <summary>Canonical server-root-relative path without leading '/', or empty if untitled.</summary>
    [ObservableProperty]
    public partial string Path { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Hostname { get; private set; } = string.Empty;

    /// <summary>Game session instance this document was opened from, if any.</summary>
    public IGame? OriginGame => openedGame;

    /// <summary>Server this document belongs to (its origin), if it has been opened/saved.</summary>
    public Guid? OriginServerGuid { get; private set; }

    [ObservableProperty]
    public partial bool IsDirty { get; private set; }

    /// <summary>Set when the file changed on the server while open (spec §11.2); cleared on (re)open/save.</summary>
    [ObservableProperty]
    public partial bool IsChangedExternally { get; private set; }

    public void MarkChangedExternally() => IsChangedExternally = true;

    /// <summary>Tab tooltip explaining <see cref="IsChangedExternally"/>; null while the badge is hidden.</summary>
    public string? ChangedExternallyToolTip => IsChangedExternally
        ? "Changed on disk since it was opened — for example by the terminal or a running script.\n" +
          "This tab shows an out-of-date copy. Reopen the file to load the new version (close this tab first;\n" +
          "unsaved edits here will be lost), or use Save As to keep your version as a different file."
        : null;

    /// <summary>
    /// Reconciles a file-change notification for this document with the file's current
    /// on-disk state. The editor's own saves (and the create-on-open of a new file) raise
    /// the same notification as genuine external changes, so disk content matching the
    /// last opened/saved snapshot only adopts its timestamp. Otherwise a clean document
    /// reloads the new content, while a dirty document asks before replacing the unsaved
    /// buffer; declining keeps the edits and shows the changed-externally badge. A null
    /// <paramref name="currentOnDisk"/> means the file no longer exists (deleted, or its
    /// server is no longer readable) and keeps the badge. Returns true when the badge is
    /// now set.
    /// </summary>
    public async Task<bool> NoteFileChangedOnDiskAsync(FileContentView? currentOnDisk)
    {
        if (currentOnDisk is null)
        {
            MarkChangedExternally();
            return true;
        }

        if (string.Equals(currentOnDisk.Content, savedText, StringComparison.Ordinal))
        {
            // Disk matches the last opened/saved snapshot (our own save, or an external
            // rewrite with identical content): adopt its timestamp so the next save's
            // expected-modified guard passes instead of failing spuriously.
            OpenedModifiedAt = currentOnDisk.Modified;
            IsChangedExternally = false;
            return false;
        }

        if (IsDirty)
        {
            var overwrite = await dialogs.ConfirmAsync(
                "File changed externally",
                $"'{FileName}' changed on disk while you have unsaved changes.\n\n" +
                "Overwrite your unsaved changes with the new file content?\n" +
                "Choosing No keeps your edits and the changed-on-disk warning.");
            if (!overwrite)
            {
                MarkChangedExternally();
                return true;
            }
        }

        savedText = currentOnDisk.Content;
        Text = currentOnDisk.Content;
        OpenedModifiedAt = currentOnDisk.Modified;
        IsChangedExternally = false;
        RefreshDirtyState();
        FileStatus = $"Reloaded {Path} on {Hostname} after an external change.";
        return false;
    }

    [ObservableProperty]
    public partial bool CanUndo { get; private set; }

    [ObservableProperty]
    public partial bool CanRedo { get; private set; }

    [ObservableProperty]
    public partial string FileStatus { get; private set; } = "No file open.";

    [ObservableProperty]
    public partial string ModifiedText { get; private set; } = "—";

    [ObservableProperty]
    public partial int CaretLine { get; private set; } = 1;

    [ObservableProperty]
    public partial int CaretColumn { get; private set; } = 1;

    /// <summary>Thread count used when running this script from the editor (at least 1).</summary>
    [ObservableProperty]
    public partial int RunThreads { get; set; } = 1;

    /// <summary>Whitespace-separated arguments passed to this script when run from the editor.</summary>
    [ObservableProperty]
    public partial string RunArgsText { get; set; } = string.Empty;

    partial void OnRunThreadsChanged(int value)
    {
        var clamped = Math.Clamp(value, 1, 1024);
        if (clamped != value)
            RunThreads = clamped;
        DecreaseRunThreadsCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void IncreaseRunThreads() => RunThreads++;

    [RelayCommand(CanExecute = nameof(CanDecreaseRunThreads))]
    private void DecreaseRunThreads() => RunThreads--;

    private bool CanDecreaseRunThreads() => RunThreads > 1;

    [ObservableProperty]
    public partial DateTimeOffset? OpenedModifiedAt { get; private set; }

    /// <summary>RAM measurement associated with this document's current buffer.</summary>
    public EditorRamMeasurement? RamMeasurement { get; private set; }

    public void SetRamMeasurement(EditorRamMeasurement? measurement)
    {
        RamMeasurement = measurement;
        OnPropertyChanged(nameof(RamMeasurement));
    }

    /// <summary>Combined diagnostics from the document's latest run and RAM measurement.</summary>
    public ObservableCollection<EditorDiagnosticViewModel> Diagnostics { get; } = [];

    private IReadOnlyList<EditorDiagnosticViewModel> runDiagnostics = [];
    private IReadOnlyList<EditorDiagnosticViewModel> ramDiagnostics = [];

    public void SetDiagnostics(IEnumerable<NullByte.Core.Scripting.ScriptDiagnosticInfo> diagnostics)
    {
        runDiagnostics = diagnostics.Select(EditorDiagnosticViewModel.FromInfo).ToArray();
        RefreshDiagnostics();
    }

    public void SetRamDiagnostics(IEnumerable<NullByte.Core.Scripting.ScriptDiagnosticInfo> diagnostics)
    {
        ramDiagnostics = diagnostics.Select(EditorDiagnosticViewModel.FromInfo).ToArray();
        RefreshDiagnostics();
    }

    private void RefreshDiagnostics()
    {
        Diagnostics.Clear();
        foreach (var diagnostic in runDiagnostics.Concat(ramDiagnostics).Distinct())
            Diagnostics.Add(diagnostic);
    }

    public string FileName => Path.Length == 0
        ? DocumentName
        : Path[(Path.LastIndexOf('/') + 1)..];

    public string DocumentDisplayName => IsDirty ? $"{FileName} *" : FileName;

    /// <summary>Tab header: `&lt;server&gt;:&lt;filename&gt;` for files (bare name for untitled tabs).</summary>
    public string TabTitle => Hostname.Length > 0 ? $"{Hostname}:{FileName}" : FileName;

    /// <summary>Script extensions recognised by the editor: `.cs` and the legacy `.cx`.</summary>
    public static bool IsScriptPath(string path) =>
        path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".cx", StringComparison.OrdinalIgnoreCase);

    /// <summary>Script documents are `.cs`/`.cx` files (case-insensitive extension check).</summary>
    public bool IsScript => IsScriptPath(Path);

    public string LanguageName => GetLanguageName(Path);

    public string BadgeText => Path.ToLowerInvariant() switch
    {
        var p when p.EndsWith(".cx") => "CX",
        var p when p.EndsWith(".cs") => "CS",
        var p when p.EndsWith(".txt") => "TXT",
        var p when p.EndsWith(".md") => "MD",
        var p when p.EndsWith(".json") => "{}",
        _ => string.Empty,
    };

    public string DisplayPath => Path.Length == 0 ? "—" : "/" + Path;

    /// <summary>UTF-8 byte count of the current buffer (File Info size definition).</summary>
    public int SizeBytes => Encoding.UTF8.GetByteCount(Text);

    public string SizeDisplay => FormatSize(SizeBytes);

    /// <summary>Resolves a typed path against the profile's working directory, as the former editor did.</summary>
    public static string ResolveCanonical(PlayerProfileView profile, string path) =>
        path.StartsWith('/') ? path[1..]
        : profile.CurrentDirectory.Length == 0 ? path
        : profile.CurrentDirectory + "/" + path;

    public static string GetLanguageName(string path) => path.ToLowerInvariant() switch
    {
        var p when p.EndsWith(".cs") || p.EndsWith(".cx") => "C#",
        var p when p.EndsWith(".json") => "JSON",
        var p when p.EndsWith(".md") => "Markdown",
        var p when p.EndsWith(".xml") => "XML",
        _ => "Plain Text",
    };

    /// <summary>
    /// Opens a virtual file into this (new) document. Returns false on any rejection.
    /// With <paramref name="targetServerId"/> the file is read root-relative from that
    /// (discovered) server instead of the connected server.
    /// </summary>
    public async Task<bool> OpenAsync(string path, bool createIfMissing = false, Guid? targetServerId = null)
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
            var isCrossServer = targetServerId is { } target && target != profile.CurrentServerId;
            if (!isCrossServer && profile.CurrentServerId is null)
            {
                await dialogs.ShowErrorAsync("Open file failed", "The player is not connected to a server.");
                return false;
            }

            var effectiveServerId = isCrossServer ? targetServerId!.Value : profile.CurrentServerId!.Value;
            var resolvedPath = isCrossServer
                ? (path.StartsWith('/') ? path[1..] : path)
                : ResolveCanonical(profile, path);

            file = await queries.QueryAsync(new GetFileContentQuery(effectiveServerId, resolvedPath));
            if (file is null && createIfMissing)
            {
                var createCommand = isCrossServer
                    ? new EditorFileCommand(
                        EditorFileOperation.Write, "/" + resolvedPath, string.Empty,
                        effectiveServerId.ToString(), null, effectiveServerId)
                    : new EditorFileCommand(
                        EditorFileOperation.Write, path, string.Empty, effectiveServerId.ToString());
                var createResult = await game.SubmitAsync(
                    createCommand,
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
                    effectiveServerId,
                    createdFile.Path,
                    createdFile.Content,
                    createdFile.ModifiedAt,
                    createdFile.ModifiedAt);
                createdHostname = createdFile.Hostname;
                createdModifiedAt = createdFile.ModifiedAt;
            }

            server = await queries.QueryAsync(new GetServerDetailsQuery(effectiveServerId));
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

        SetDocument(file.Path, file.Content);
        openedPath = file.Path;
        OriginServerId = file.ServerId.ToString();
        OriginServerGuid = file.ServerId;
        openedGame = game;
        OpenedModifiedAt = createdModifiedAt ?? file.Modified;
        Hostname = createdHostname ?? server?.Hostname ?? file.ServerId.ToString();
        ModifiedText = FormatModified(createdModifiedAt ?? file.Modified);
        FileStatus = $"Opened {file.Path} on {Hostname}.";
        CanUndo = false;
        CanRedo = false;
        return true;
    }

    /// <summary>
    /// Saves in place to the document's origin server (which may differ from the connected
    /// server) when the origin session is still active; otherwise reports
    /// <see cref="EditorSaveOutcome.NeedsSaveAs"/> unless <paramref name="saveAsPath"/>
    /// supplies a destination on the connected server.
    /// </summary>
    public async Task<EditorSaveOutcome> SaveAsync(string? saveAsPath = null)
    {
        // Capture the exact buffer submitted for this save. The user may continue editing
        // while the game command is being processed; those later edits must remain dirty.
        var contentSnapshot = Text;
        var effectivePath = saveAsPath ?? Path;
        if (string.IsNullOrWhiteSpace(effectivePath))
            return EditorSaveOutcome.NeedsSaveAs;

        if (session is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", "The game session is not available.");
            return EditorSaveOutcome.Failed;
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
            return EditorSaveOutcome.Failed;
        }

        if (!ReferenceEquals(game, session.Current))
        {
            await dialogs.ShowErrorAsync("Save file failed", "The active game session changed while the player profile was being read.");
            return EditorSaveOutcome.Failed;
        }

        var isSavingOpenedFile = saveAsPath is null
            && openedPath is not null
            && string.Equals(effectivePath, openedPath, StringComparison.Ordinal);
        if (isSavingOpenedFile && !ReferenceEquals(game, openedGame))
            return EditorSaveOutcome.NeedsSaveAs;

        var currentServerId = profile.CurrentServerId?.ToString("D");
        if (!isSavingOpenedFile && currentServerId is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", "The player is not connected to a server.");
            return EditorSaveOutcome.Failed;
        }

        // Open-file paths are canonical and server-root-relative. Resolve them as absolute
        // paths so the command handler does not prepend the current working directory again.
        var writePath = isSavingOpenedFile ? "/" + openedPath! : effectivePath;
        var expectedServerId = isSavingOpenedFile ? OriginServerId : currentServerId;

        CommandResult<EditorFileResult> result;
        try
        {
            result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    writePath,
                    contentSnapshot,
                    expectedServerId,
                    isSavingOpenedFile ? OpenedModifiedAt : null,
                    isSavingOpenedFile ? OriginServerGuid : null,
                    MustNotExist: !isSavingOpenedFile),
                new Actor(ActorKind.Ui, string.Empty));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await dialogs.ShowErrorAsync("Save file failed", exception.Message);
            return EditorSaveOutcome.Failed;
        }

        if (!result.IsSuccess || result.Value is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", result.Message ?? "The file could not be saved.");
            return EditorSaveOutcome.Failed;
        }

        var file = result.Value;
        Path = file.Path;
        DocumentName = file.Path;
        openedPath = file.Path;
        OriginServerId = file.ServerId;
        OriginServerGuid = Guid.TryParse(file.ServerId, out var originGuid) ? originGuid : OriginServerGuid;
        openedGame = game;
        OpenedModifiedAt = file.ModifiedAt;
        Hostname = file.Hostname;
        ModifiedText = FormatModified(file.ModifiedAt);
        IsChangedExternally = false;
        MarkSaved(contentSnapshot);
        RaiseKindChanged();
        FileStatus = $"Saved {file.Path} on {file.Hostname}.";
        return EditorSaveOutcome.Saved;
    }

    private string? OriginServerId { get; set; }

    /// <summary>Replaces the in-memory document and marks its initial content as saved.</summary>
    public void SetDocument(string name, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(content);
        DocumentName = name;
        Path = name;
        Text = content;
        savedText = content;
        IsChangedExternally = false;
        RefreshDirtyState();
    }

    public void MarkSaved() => MarkSaved(Text);

    /// <summary>Marks the exact content snapshot that was persisted as saved.</summary>
    public void MarkSaved(string savedContent)
    {
        ArgumentNullException.ThrowIfNull(savedContent);
        savedText = savedContent;
        RefreshDirtyState();
    }

    public void UpdateUndoState(bool canUndo, bool canRedo)
    {
        CanUndo = canUndo;
        CanRedo = canRedo;
    }

    public void SetCaret(int line, int column)
    {
        CaretLine = Math.Max(1, line);
        CaretColumn = Math.Max(1, column);
    }

    partial void OnHostnameChanged(string value) => OnPropertyChanged(nameof(TabTitle));

    private void RaiseKindChanged()
    {
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(TabTitle));
        OnPropertyChanged(nameof(DocumentDisplayName));
        OnPropertyChanged(nameof(IsScript));
        OnPropertyChanged(nameof(LanguageName));
        OnPropertyChanged(nameof(BadgeText));
        OnPropertyChanged(nameof(DisplayPath));
    }

    partial void OnTextChanged(string value)
    {
        TextVersion++;
        RefreshDirtyState();
        OnPropertyChanged(nameof(SizeBytes));
        OnPropertyChanged(nameof(SizeDisplay));

        // Diagnostics describe a specific source snapshot. Once that snapshot changes,
        // neither the previous Run result nor the previous RAM analysis is current.
        if (runDiagnostics.Count > 0 || ramDiagnostics.Count > 0)
        {
            runDiagnostics = [];
            ramDiagnostics = [];
            RefreshDiagnostics();
        }

        if (RamMeasurement is not null)
            SetRamMeasurement(null);
    }

    partial void OnDocumentNameChanged(string value)
    {
        OnPropertyChanged(nameof(DocumentDisplayName));
        OnPropertyChanged(nameof(FileName));
    }

    partial void OnPathChanged(string value)
    {
        TextVersion++;
        RaiseKindChanged();
        SetRamMeasurement(null);
        SetDiagnostics([]);
        SetRamDiagnostics([]);
    }

    partial void OnIsDirtyChanged(bool value)
    {
        OnPropertyChanged(nameof(DocumentDisplayName));
        if (OpenedModifiedAt is { } modified)
            ModifiedText = FormatModified(modified) + (value ? " · unsaved changes" : string.Empty);
    }

    partial void OnOpenedModifiedAtChanged(DateTimeOffset? value)
    {
        if (value is { } modified)
            ModifiedText = FormatModified(modified) + (IsDirty ? " · unsaved changes" : string.Empty);
    }

    partial void OnIsChangedExternallyChanged(bool value) =>
        OnPropertyChanged(nameof(ChangedExternallyToolTip));

    private void RefreshDirtyState() => IsDirty = !string.Equals(Text, savedText, StringComparison.Ordinal);

    private static string FormatModified(DateTimeOffset modified) =>
        modified.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private static string FormatSize(int bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:0.0} KB",
        _ => $"{bytes / (1024.0 * 1024.0):0.0} MB",
    };
}
