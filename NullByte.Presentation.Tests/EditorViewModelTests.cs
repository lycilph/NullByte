using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class EditorViewModelTests
{
    [Fact]
    public void Text_WhenChangedFromSavedContent_MarksDocumentDirty()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("notes.txt", "original");
        viewModel.Text = "changed";

        Assert.True(viewModel.IsDirty);
        Assert.Equal("notes.txt *", viewModel.DocumentDisplayName);
    }

    [Fact]
    public void Text_WhenRestoredToSavedContent_MarksDocumentClean()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("notes.txt", "original");
        viewModel.Text = "changed";
        viewModel.Text = "original";

        Assert.False(viewModel.IsDirty);
        Assert.Equal("notes.txt", viewModel.DocumentDisplayName);
    }

    [Fact]
    public void MarkSaved_WhenDocumentIsDirty_ResetsDirtyState()
    {
        var viewModel = CreateViewModel();
        viewModel.SetDocument("notes.txt", "original");
        viewModel.Text = "changed";

        viewModel.MarkSaved();

        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public void FindNextCommand_WhenSearchTextIsAvailable_RaisesSearchRequest()
    {
        var viewModel = CreateViewModel();
        var requestedAction = (EditorSearchAction?)null;
        viewModel.SearchRequested += action => requestedAction = action;
        viewModel.FindText = "needle";

        viewModel.FindNextCommand.Execute(null);

        Assert.Equal(EditorSearchAction.FindNext, requestedAction);
    }

    [Fact]
    public void UndoCommand_WhenUndoIsAvailable_RaisesUndoRequest()
    {
        var viewModel = CreateViewModel();
        var requested = false;
        viewModel.UndoRequested += () => requested = true;
        viewModel.UpdateUndoState(canUndo: true, canRedo: false);

        viewModel.UndoCommand.Execute(null);

        Assert.True(requested);
    }

    [Fact]
    public async Task NewDocumentCommand_WhenDocumentIsDirtyAndDiscardIsDeclined_KeepsCurrentDocument()
    {
        var dialogs = new FakeUserDialogService(confirmResult: false);
        var viewModel = new EditorViewModel(dialogs);
        viewModel.SetDocument("notes.txt", "content");
        viewModel.Text = "modified";

        await viewModel.NewDocumentCommand.ExecuteAsync(null);

        Assert.Equal("notes.txt", viewModel.DocumentName);
        Assert.Equal("modified", viewModel.Text);
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public async Task NewDocumentCommand_WhenDocumentIsDirtyAndDiscardIsConfirmed_CreatesCleanDocument()
    {
        var dialogs = new FakeUserDialogService(confirmResult: true);
        var viewModel = new EditorViewModel(dialogs);
        viewModel.SetDocument("notes.txt", "content");
        viewModel.Text = "modified";

        await viewModel.NewDocumentCommand.ExecuteAsync(null);

        Assert.Equal("Untitled", viewModel.DocumentName);
        Assert.Empty(viewModel.Text);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public async Task SaveFileCommand_WhenSavingOpenedFileOnSameServer_Succeeds()
    {
        var file = new EditorFileResult(
            "00000000-0000-0000-0000-000000000001",
            "home",
            "notes.txt",
            "loaded content",
            DateTimeOffset.UnixEpoch);
        var game = new FakeGame(file);
        var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session)
        {
            FilePath = "notes.txt"
        };

        await viewModel.OpenFileCommand.ExecuteAsync(null);
        viewModel.Text = "updated content";
        await viewModel.SaveFileCommand.ExecuteAsync(null);

        Assert.Empty(dialogs.Errors);
        Assert.False(viewModel.IsDirty);
        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal(file.ServerId, command.ExpectedServerId);

        await session.DisposeAsync();
    }

    [Fact]
    public async Task OpenFileAsync_WithRelativePath_ResolvesAgainstWorkingDirectory()
    {
        var file = new EditorFileResult(
            "00000000-0000-0000-0000-000000000001",
            "home",
            "scripts/tool.cs",
            "content",
            DateTimeOffset.UnixEpoch);
        var game = new FakeGame(file) { CurrentDirectory = "scripts" };
        await using var session = new GameSession(game);
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session);

        var opened = await viewModel.OpenFileAsync("tool.cs");

        Assert.True(opened);
        Assert.Equal("scripts/tool.cs", game.LastQueriedPath);
        Assert.Equal("content", viewModel.Text);
    }

    [Fact]
    public async Task SaveFileCommand_WhenOpenedFromSubdirectory_UsesCanonicalAbsolutePath()
    {
        var file = new EditorFileResult(
            "00000000-0000-0000-0000-000000000001",
            "home",
            "scripts/tool.cs",
            "original",
            DateTimeOffset.UnixEpoch);
        var game = new FakeGame(file) { CurrentDirectory = "scripts" };
        await using var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session);

        Assert.True(await viewModel.OpenFileAsync("tool.cs"));
        viewModel.Text = "updated";
        await viewModel.SaveFileCommand.ExecuteAsync(null);

        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal("/scripts/tool.cs", command.Path);
        Assert.Empty(dialogs.Errors);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public async Task OpenFileAsync_WithAbsolutePath_OpensFromServerRoot()
    {
        var file = new EditorFileResult(
            "00000000-0000-0000-0000-000000000001",
            "home",
            "scripts/tool.cs",
            "content",
            DateTimeOffset.UnixEpoch);
        var game = new FakeGame(file) { CurrentDirectory = "other" };
        await using var session = new GameSession(game);
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session);

        var opened = await viewModel.OpenFileAsync("/scripts/tool.cs");

        Assert.True(opened);
        Assert.Equal("scripts/tool.cs", game.LastQueriedPath);
    }

    [Fact]
    public async Task OpenFileAsync_WhenFileDoesNotExistAndCreateIfMissingIsTrue_CreatesAndOpensEmptyFile()
    {
        var file = new EditorFileResult(
            "00000000-0000-0000-0000-000000000001",
            "home",
            "scripts/placeholder.cs",
            string.Empty,
            DateTimeOffset.UnixEpoch);
        var game = new FakeGame(file) { CurrentDirectory = "scripts", FileExists = false };
        await using var session = new GameSession(game);
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session);

        var opened = await viewModel.OpenFileAsync("new.cs", createIfMissing: true);

        Assert.True(opened);
        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal(EditorFileOperation.Write, command.Operation);
        Assert.Equal("new.cs", command.Path);
        Assert.Equal(string.Empty, command.Content);
        Assert.Equal(file.ServerId, command.ExpectedServerId);
        Assert.Equal("scripts/new.cs", viewModel.FilePath);
        Assert.Empty(viewModel.Text);
        Assert.False(viewModel.IsDirty);
        Assert.Equal("Opened scripts/new.cs on home.", viewModel.FileStatus);

        viewModel.Text = "class NewFile {}";
        await viewModel.SaveFileCommand.ExecuteAsync(null);

        var saveCommand = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal("/scripts/new.cs", saveCommand.Path);
        Assert.Equal("class NewFile {}", saveCommand.Content);
        Assert.False(viewModel.IsDirty);
    }

    [Fact]
    public async Task OpenFileAsync_WhenFileDoesNotExistAndCreateIfMissingIsFalse_DoesNotCreateFile()
    {
        var file = new EditorFileResult(
            "00000000-0000-0000-0000-000000000001",
            "home",
            "scripts/placeholder.cs",
            string.Empty,
            DateTimeOffset.UnixEpoch);
        var game = new FakeGame(file) { CurrentDirectory = "scripts", FileExists = false };
        await using var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session);

        var opened = await viewModel.OpenFileAsync("new.cs");

        Assert.False(opened);
        Assert.Null(game.LastSubmittedCommand);
        Assert.Contains(dialogs.Errors, message => message.Contains("File not found", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OpenFileAsync_WhenUnsavedChangesAreRejected_KeepsCurrentDocument()
    {
        var file = new EditorFileResult(
            "00000000-0000-0000-0000-000000000001",
            "home",
            "new.txt",
            "new content",
            DateTimeOffset.UnixEpoch);
        await using var session = new GameSession(new FakeGame(file));
        var viewModel = new EditorViewModel(new FakeUserDialogService(false), session);
        viewModel.SetDocument("current.txt", "original");
        viewModel.Text = "modified";
        viewModel.FilePath = "current.txt";

        var opened = await viewModel.OpenFileAsync("new.txt");

        Assert.False(opened);
        Assert.Equal("current.txt", viewModel.DocumentName);
        Assert.Equal("current.txt", viewModel.FilePath);
        Assert.Equal("modified", viewModel.Text);
    }

    [Fact]
    public async Task OpenFileCommand_WhenSessionChangesDuringRead_KeepsCurrentDocument()
    {
        var file = new EditorFileResult("00000000-0000-0000-0000-000000000001", "home", "notes.txt", "loaded content", DateTimeOffset.UnixEpoch);
        var originalGame = new FakeGame(file);
        var replacementGame = new FakeGame(file);
        var session = new GameSession(originalGame);
        originalGame.OnQuery = () => session.ReplaceAsync(replacementGame).AsTask();
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session)
        {
            FilePath = "notes.txt"
        };

        await viewModel.OpenFileCommand.ExecuteAsync(null);

        Assert.Equal("Untitled", viewModel.DocumentName);
        Assert.Empty(viewModel.Text);
        Assert.Contains(dialogs.Errors, message => message.Contains("session changed", StringComparison.OrdinalIgnoreCase));

        await session.DisposeAsync();
    }

    private static EditorViewModel CreateViewModel() => new(new FakeUserDialogService(true));

    private sealed class FakeUserDialogService(bool confirmResult) : IUserDialogService
    {
        public List<string> Errors { get; } = [];

        public Task<bool> ConfirmAsync(string title, string message) => Task.FromResult(confirmResult);
        public Task ShowInformationAsync(string title, string message) => Task.CompletedTask;
        public Task ShowErrorAsync(string title, string message)
        {
            Errors.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeGame(EditorFileResult file) : IGame, IGameQueries
    {
        public Func<Task>? OnQuery { get; set; }

        public string CurrentDirectory { get; set; } = string.Empty;

        public bool FileExists { get; set; } = true;

        public string? LastQueriedPath { get; private set; }

        public object? LastSubmittedCommand { get; private set; }

        public GameDynamicView Current => null!;
        public IObservable<GameDynamicView> Views => null!;
        public IObservable<GameEvent> Events => null!;
        public GameClock Clock => null!;

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default)
        {
            LastSubmittedCommand = command;
            object result = command is EditorFileCommand { Operation: EditorFileOperation.Write } write
                ? new EditorFileResult(
                    file.ServerId,
                    file.Hostname,
                    write.Path.StartsWith('/')
                        ? write.Path[1..]
                        : CurrentDirectory.Length == 0 ? write.Path : CurrentDirectory + "/" + write.Path,
                    write.Content!,
                    file.ModifiedAt)
                : file;
            return Task.FromResult(CommandResult<TResult>.Success((TResult)result));
        }

        public async Task<TResult> QueryAsync<TResult>(
            IGameQuery<TResult> query,
            CancellationToken cancellationToken = default)
        {
            if (OnQuery is not null)
                await OnQuery();

            var serverId = Guid.Parse(file.ServerId);
            object result = query switch
            {
                GetPlayerProfileQuery => new PlayerProfileView(
                    serverId,
                    serverId,
                    CurrentDirectory,
                    ImmutableArray.Create(serverId)),
                GetFileContentQuery fileQuery => FileExists ? ReadFile(fileQuery) : null!,
                GetServerDetailsQuery => new ServerDetailsView(
                    serverId,
                    file.Hostname,
                    0,
                    0,
                    1,
                    1,
                    8,
                    true,
                    1,
                    1,
                    1,
                    false,
                    []),
                _ => throw new NotSupportedException($"Query '{query.GetType().Name}' is not supported.")
            };

            return (TResult)result;
        }

        private FileContentView ReadFile(GetFileContentQuery query)
        {
            LastQueriedPath = query.Path;
            return new FileContentView(
                query.ServerId,
                file.Path,
                file.Content,
                DateTimeOffset.UnixEpoch,
                file.ModifiedAt);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
