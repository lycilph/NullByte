using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Presentation.Services;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace NullByte.ViewModels.Editor;

/// <summary>Outcome of a save attempt on one editor document.</summary>
public enum EditorSaveOutcome
{
    Saved,
    /// <summary>The document has no in-place identity here; the caller must collect a save-as path.</summary>
    NeedsSaveAs,
    Failed,
}

/// <summary>One compiler/RAM diagnostic belonging to a single document (spec §8.4).</summary>
public sealed record EditorDiagnosticViewModel(string Text, string? File, int Line, int Column)
{
    /// <summary>Parses the `file(line,col): severity ID: message` string form; unparseable entries keep the raw text.</summary>
    public static EditorDiagnosticViewModel Parse(string text)
    {
        var open = text.IndexOf('(');
        var close = open >= 0 ? text.IndexOf(')', open) : -1;
        if (open > 0 && close > open)
        {
            var inside = text[(open + 1)..close];
            var comma = inside.IndexOf(',');
            if (comma > 0
                && int.TryParse(inside.AsSpan(0, comma), out var line)
                && int.TryParse(inside.AsSpan(comma + 1), out var column))
            {
                return new EditorDiagnosticViewModel(text, text[..open], line, column);
            }
        }

        return new EditorDiagnosticViewModel(text, null, 0, 0);
    }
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

    [ObservableProperty]
    public partial bool IsDirty { get; private set; }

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

    [ObservableProperty]
    public partial DateTimeOffset? OpenedModifiedAt { get; private set; }

    /// <summary>Diagnostics from this document's last RAM measurement / run attempt. Always empty for plain documents.</summary>
    public ObservableCollection<EditorDiagnosticViewModel> Diagnostics { get; } = [];

    public void SetDiagnostics(IEnumerable<string> diagnostics)
    {
        Diagnostics.Clear();
        foreach (var diagnostic in diagnostics)
            Diagnostics.Add(EditorDiagnosticViewModel.Parse(diagnostic));
    }

    public string FileName => Path.Length == 0
        ? DocumentName
        : Path[(Path.LastIndexOf('/') + 1)..];

    public string DocumentDisplayName => IsDirty ? $"{FileName} *" : FileName;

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

    /// <summary>Opens a virtual file into this (new) document. Returns false on any rejection.</summary>
    public async Task<bool> OpenAsync(string path, bool createIfMissing = false)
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

            var resolvedPath = ResolveCanonical(profile, path);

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

        SetDocument(file.Path, file.Content);
        openedPath = file.Path;
        OriginServerId = file.ServerId.ToString();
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
    /// Saves in place when this document's origin still matches the active session and
    /// server; otherwise reports <see cref="EditorSaveOutcome.NeedsSaveAs"/> unless
    /// <paramref name="saveAsPath"/> supplies the destination.
    /// </summary>
    public async Task<EditorSaveOutcome> SaveAsync(string? saveAsPath = null)
    {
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

        var currentServerId = profile.CurrentServerId?.ToString("D");
        if (currentServerId is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", "The player is not connected to a server.");
            return EditorSaveOutcome.Failed;
        }

        var isSavingOpenedFile = saveAsPath is null
            && openedPath is not null
            && string.Equals(effectivePath, openedPath, StringComparison.Ordinal);
        if (isSavingOpenedFile
            && (!ReferenceEquals(game, openedGame)
                || !string.Equals(currentServerId, OriginServerId, StringComparison.Ordinal)))
        {
            return EditorSaveOutcome.NeedsSaveAs;
        }

        // Open-file paths are canonical and server-root-relative. Resolve them as absolute
        // paths so the command handler does not prepend the current working directory again.
        var writePath = isSavingOpenedFile ? "/" + openedPath! : effectivePath;

        CommandResult<EditorFileResult> result;
        try
        {
            result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    writePath,
                    Text,
                    currentServerId,
                    isSavingOpenedFile ? OpenedModifiedAt : null),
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
        openedGame = game;
        OpenedModifiedAt = file.ModifiedAt;
        Hostname = file.Hostname;
        ModifiedText = FormatModified(file.ModifiedAt);
        MarkSaved();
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
        RefreshDirtyState();
    }

    public void MarkSaved()
    {
        savedText = Text;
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

    private void RaiseKindChanged()
    {
        OnPropertyChanged(nameof(FileName));
        OnPropertyChanged(nameof(DocumentDisplayName));
        OnPropertyChanged(nameof(IsScript));
        OnPropertyChanged(nameof(LanguageName));
        OnPropertyChanged(nameof(BadgeText));
        OnPropertyChanged(nameof(DisplayPath));
    }

    partial void OnTextChanged(string value)
    {
        RefreshDirtyState();
        OnPropertyChanged(nameof(SizeBytes));
        OnPropertyChanged(nameof(SizeDisplay));
    }

    partial void OnDocumentNameChanged(string value)
    {
        OnPropertyChanged(nameof(DocumentDisplayName));
        OnPropertyChanged(nameof(FileName));
    }

    partial void OnPathChanged(string value)
    {
        RaiseKindChanged();
    }

    partial void OnIsDirtyChanged(bool value)
    {
        OnPropertyChanged(nameof(DocumentDisplayName));
        if (OpenedModifiedAt is { } modified)
            ModifiedText = FormatModified(modified) + (value ? " · unsaved changes" : string.Empty);
    }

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
