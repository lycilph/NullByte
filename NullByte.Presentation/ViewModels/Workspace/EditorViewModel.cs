using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Presentation.Services;

namespace NullByte.ViewModels.Workspace;

/// <summary>Owns the editor document and coordinates persistence through Core file commands.</summary>
public partial class EditorViewModel : ObservableObject
{
    private readonly IUserDialogService dialogs;
    private readonly IGameSession? session;
    private string savedText = string.Empty;
    private string? openedServerId;
    private string? openedPath;
    private IGame? openedGame;
    private DateTimeOffset? openedFileModifiedAt;

    public EditorViewModel(IUserDialogService dialogs, IGameSession? session = null)
    {
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
        this.session = session;
    }

    public event Action? UndoRequested;
    public event Action? RedoRequested;
    public event Action<EditorSearchAction>? SearchRequested;

    [ObservableProperty]
    public partial string Text { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DocumentName { get; private set; } = "Untitled";

    [ObservableProperty]
    public partial string FilePath { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DocumentServerName { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsDirty { get; private set; }

    [ObservableProperty]
    public partial bool CanUndo { get; private set; }

    [ObservableProperty]
    public partial bool CanRedo { get; private set; }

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

    public string DocumentDisplayName => IsDirty ? $"{DocumentName} *" : DocumentName;
    public bool CanSearch => !string.IsNullOrEmpty(FindText);

    [RelayCommand]
    private async Task NewDocumentAsync()
    {
        if (!await ConfirmDiscardIfDirtyAsync("create a new document"))
            return;

        SetDocument("Untitled", string.Empty);
        FilePath = string.Empty;
        openedServerId = null;
        openedPath = null;
        openedGame = null;
        openedFileModifiedAt = null;
        DocumentServerName = string.Empty;
        FileStatus = "New document.";
        ResetEditorState();
    }

    [RelayCommand]
    private Task OpenFileAsync() => OpenFileAsync(FilePath);

    /// <summary>Opens a virtual file, preserving the existing unsaved-change and session checks.</summary>
    public async Task<bool> OpenFileAsync(string path, bool createIfMissing = false)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            await dialogs.ShowInformationAsync("Open file", "Enter a virtual file path first.");
            return false;
        }

        var previousPath = FilePath;
        FilePath = path;
        if (!await ConfirmDiscardIfDirtyAsync("open another file"))
        {
            FilePath = previousPath;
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

        SetDocument(file.Path, file.Content);
        FilePath = file.Path;
        openedServerId = file.ServerId.ToString();
        openedPath = file.Path;
        openedGame = game;
        openedFileModifiedAt = createdModifiedAt ?? file.Modified;
        DocumentServerName = createdHostname ?? server?.Hostname ?? file.ServerId.ToString();
        FileStatus = $"Opened {file.Path} on {DocumentServerName}.";
        CanUndo = false;
        CanRedo = false;
        return true;
    }

    [RelayCommand]
    private async Task SaveFileAsync()
    {
        if (string.IsNullOrWhiteSpace(FilePath))
        {
            await dialogs.ShowInformationAsync("Save file", "Enter a virtual file path first.");
            return;
        }

        if (session is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", "The game session is not available.");
            return;
        }

        var game = session.Current;
        var queries = session.Queries;
        PlayerProfileView profile;
        try
        {
            profile = await session.Queries.QueryAsync(new GetPlayerProfileQuery());
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await dialogs.ShowErrorAsync("Save file failed", exception.Message);
            return;
        }

        if (!ReferenceEquals(game, session.Current))
        {
            await dialogs.ShowErrorAsync("Save file failed", "The active game session changed while the player profile was being read.");
            return;
        }

        var currentServerId = profile.CurrentServerId?.ToString("D");
        if (currentServerId is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", "The player is not connected to a server.");
            return;
        }

        var isSavingOpenedFile = openedServerId is not null
            && string.Equals(FilePath, openedPath, StringComparison.Ordinal);
        if (isSavingOpenedFile
            && (!ReferenceEquals(game, openedGame)
                || !string.Equals(currentServerId, openedServerId, StringComparison.Ordinal)))
        {
            await dialogs.ShowErrorAsync(
                "Save file failed",
                $"'{openedPath}' belongs to {DocumentServerName} in the game session where it was opened. The active server or game session has changed. Return to the original session and server, or change the path to save a copy in the current session.");
            return;
        }

        // Open-file paths are canonical and server-root-relative. Resolve them as absolute
        // paths so the command handler does not prepend the current working directory again.
        var savePath = isSavingOpenedFile ? "/" + openedPath : FilePath;

        CommandResult<EditorFileResult> result;
        try
        {
            result = await game.SubmitAsync(
                new EditorFileCommand(
                    EditorFileOperation.Write,
                    savePath,
                    Text,
                    currentServerId,
                    isSavingOpenedFile ? openedFileModifiedAt : null),
                new Actor(ActorKind.Ui, string.Empty));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await dialogs.ShowErrorAsync("Save file failed", exception.Message);
            return;
        }

        if (!result.IsSuccess || result.Value is null)
        {
            await dialogs.ShowErrorAsync("Save file failed", result.Message ?? "The file could not be saved.");
            return;
        }

        var file = result.Value;
        FilePath = file.Path;
        openedPath = file.Path;
        openedServerId = file.ServerId;
        openedGame = game;
        openedFileModifiedAt = file.ModifiedAt;
        DocumentName = file.Path;
        DocumentServerName = file.Hostname;
        MarkSaved();
        FileStatus = $"Saved {file.Path} on {file.Hostname}.";
    }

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

    partial void OnTextChanged(string value) => RefreshDirtyState();

    partial void OnDocumentNameChanged(string value) => OnPropertyChanged(nameof(DocumentDisplayName));
    partial void OnIsDirtyChanged(bool value) => OnPropertyChanged(nameof(DocumentDisplayName));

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

    /// <summary>Replaces the in-memory document and marks its initial content as saved.</summary>
    public void SetDocument(string name, string content)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(content);
        DocumentName = name;
        Text = content;
        savedText = content;
        RefreshDirtyState();
        SearchStatus = string.Empty;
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

    public void SetSearchStatus(string status) => SearchStatus = status;

    private async Task<bool> ConfirmDiscardIfDirtyAsync(string action) =>
        !IsDirty || await dialogs.ConfirmAsync(
            "Discard changes",
            $"The current document has unsaved changes. Are you sure you want to {action} and discard them?");

    private void ResetEditorState()
    {
        FindText = string.Empty;
        ReplaceText = string.Empty;
        SearchStatus = string.Empty;
        CanUndo = false;
        CanRedo = false;
    }

    private void RefreshDirtyState() => IsDirty = !string.Equals(Text, savedText, StringComparison.Ordinal);
}

public enum EditorSearchAction
{
    FindNext,
    FindPrevious,
    ReplaceCurrent,
    ReplaceAll
}
