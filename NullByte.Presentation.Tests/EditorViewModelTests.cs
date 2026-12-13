using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Workspace;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests;

public sealed class EditorViewModelTests
{
    [Fact]
    public void Text_WhenChangedFromSavedContent_MarksDocumentDirty()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectedDocument.SetDocument("notes.txt", "original");

        viewModel.SelectedDocument.Text = "changed";

        Assert.True(viewModel.SelectedDocument.IsDirty);
        Assert.Equal("notes.txt *", viewModel.SelectedDocument.DocumentDisplayName);
    }

    [Fact]
    public void Text_WhenRestoredToSavedContent_MarksDocumentClean()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectedDocument.SetDocument("notes.txt", "original");
        viewModel.SelectedDocument.Text = "changed";

        viewModel.SelectedDocument.Text = "original";

        Assert.False(viewModel.SelectedDocument.IsDirty);
        Assert.Equal("notes.txt", viewModel.SelectedDocument.DocumentDisplayName);
    }

    [Fact]
    public void MarkSaved_WhenDocumentIsDirty_ResetsDirtyState()
    {
        var viewModel = CreateViewModel();
        viewModel.SelectedDocument.SetDocument("notes.txt", "original");
        viewModel.SelectedDocument.Text = "changed";

        viewModel.SelectedDocument.MarkSaved();

        Assert.False(viewModel.SelectedDocument.IsDirty);
    }

    [Fact]
    public void MarkSaved_WhenDocumentChangesAfterSavedSnapshot_RemainsDirty()
    {
        var viewModel = CreateViewModel();
        var document = viewModel.SelectedDocument;
        document.SetDocument("notes.txt", "original");

        document.Text = "snapshot sent to storage";
        document.MarkSaved("snapshot sent to storage");
        document.Text = "newer edit while save was pending";

        Assert.True(document.IsDirty);
        document.Text = "snapshot sent to storage";
        Assert.False(document.IsDirty);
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
    public void ExitEditorCommand_RaisesExitRequested()
    {
        var viewModel = CreateViewModel();
        var exitCount = 0;
        viewModel.ExitRequested += () => exitCount++;

        viewModel.ExitEditorCommand.Execute(null);

        Assert.Equal(1, exitCount);
    }

    [Fact]
    public void OpenSettingsCommand_RaisesSettingsRequested()
    {
        var viewModel = CreateViewModel();
        var requestCount = 0;
        viewModel.SettingsRequested += () => requestCount++;

        viewModel.OpenSettingsCommand.Execute(null);

        Assert.Equal(1, requestCount);
    }

    [Fact]
    public async Task ShowHelpCommand_WhenInvoked_ShowsShortcutsAndRunSemantics()
    {
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs);

        await viewModel.ShowHelpCommand.ExecuteAsync(null);

        Assert.Equal("EDITOR HELP", dialogs.InformationTitle);
        Assert.Contains("Ctrl+S", dialogs.InformationMessage);
        Assert.Contains("Ctrl+PageUp", dialogs.InformationMessage);
        Assert.Contains("saves the active .cs file", dialogs.InformationMessage);
        Assert.Contains("Plain-text documents cannot be run", dialogs.InformationMessage);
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
    public async Task NewDocumentCommand_WhenDocumentIsDirty_CreatesNewTabAndKeepsCurrentDocument()
    {
        var dialogs = new FakeUserDialogService(confirmResult: false);
        var viewModel = new EditorViewModel(dialogs);
        var original = viewModel.SelectedDocument;
        original.SetDocument("notes.txt", "content");
        original.Text = "modified";

        await viewModel.NewDocumentCommand.ExecuteAsync(null);

        Assert.Equal(0, dialogs.ConfirmCount);
        Assert.Equal(2, viewModel.Documents.Count);
        Assert.Same(original, viewModel.Documents[0]);
        Assert.Equal("modified", viewModel.Documents[0].Text);
        Assert.True(viewModel.Documents[0].IsDirty);
        Assert.NotSame(original, viewModel.SelectedDocument);
        Assert.Equal("Untitled", viewModel.SelectedDocument.DocumentName);
        Assert.Empty(viewModel.SelectedDocument.Text);
        Assert.False(viewModel.SelectedDocument.IsDirty);
    }

    [Fact]
    public async Task SaveFileCommand_WhenSavingOpenedFileOnSameServer_Succeeds()
    {
        var file = CreatePrimaryFile();
        var game = new FakeGame(file);
        var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session);
        viewModel.SelectedDocument.FilePath = "notes.txt";

        await viewModel.OpenFileCommand.ExecuteAsync(null);
        viewModel.SelectedDocument.Text = "updated content";
        await viewModel.SaveFileCommand.ExecuteAsync(null);

        Assert.Empty(dialogs.Errors);
        Assert.False(viewModel.SelectedDocument.IsDirty);
        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal(file.ServerId, command.ExpectedServerId);

        await session.DisposeAsync();
    }

    [Fact]
    public async Task SaveFileCommand_AfterSavingOpenedFile_ReportsNanoWroteStatus()
    {
        var game = new FakeGame(CreatePrimaryFile());
        await using var session = new GameSession(game);
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session);

        Assert.True(await viewModel.OpenFileAsync("notes.txt"));
        viewModel.SelectedDocument.Text = "one\ntwo";
        await viewModel.SaveFileCommand.ExecuteAsync(null);

        Assert.Equal("[ Wrote 2 lines to notes.txt ]", viewModel.FileStatus);
    }

    [Fact]
    public async Task OpenFileAsync_WithRelativePath_ResolvesAgainstWorkingDirectory()
    {
        var file = CreatePrimaryFile(path: "scripts/tool.cs");
        var game = new FakeGame(file) { CurrentDirectory = "scripts" };
        await using var session = new GameSession(game);
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session);

        var opened = await viewModel.OpenFileAsync("tool.cs");

        Assert.True(opened);
        Assert.Equal("scripts/tool.cs", game.LastQueriedPath);
        Assert.Equal("loaded content", viewModel.SelectedDocument.Text);
        Assert.Equal(2, viewModel.Documents.Count);
    }

    [Fact]
    public async Task SaveFileCommand_WhenOpenedFromSubdirectory_UsesCanonicalAbsolutePath()
    {
        var file = CreatePrimaryFile(path: "scripts/tool.cs", content: "original");
        var game = new FakeGame(file) { CurrentDirectory = "scripts" };
        await using var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session);

        Assert.True(await viewModel.OpenFileAsync("tool.cs"));
        viewModel.SelectedDocument.Text = "updated";
        await viewModel.SaveFileCommand.ExecuteAsync(null);

        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal("/scripts/tool.cs", command.Path);
        Assert.Empty(dialogs.Errors);
        Assert.False(viewModel.SelectedDocument.IsDirty);
    }

    [Fact]
    public async Task OpenFileAsync_WithAbsolutePath_OpensFromServerRoot()
    {
        var file = CreatePrimaryFile(path: "scripts/tool.cs");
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
        var file = CreatePrimaryFile(path: "scripts/placeholder.cs", content: string.Empty);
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
        Assert.Equal("scripts/new.cs", viewModel.SelectedDocument.FilePath);
        Assert.Empty(viewModel.SelectedDocument.Text);
        Assert.False(viewModel.SelectedDocument.IsDirty);
        Assert.Equal("Opened scripts/new.cs on home.", viewModel.FileStatus);

        viewModel.SelectedDocument.Text = "class NewFile {}";
        await viewModel.SaveFileCommand.ExecuteAsync(null);

        var saveCommand = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal("/scripts/new.cs", saveCommand.Path);
        Assert.Equal("class NewFile {}", saveCommand.Content);
        Assert.False(viewModel.SelectedDocument.IsDirty);
    }

    [Fact]
    public async Task OpenFileAsync_WhenFileDoesNotExistAndCreateIfMissingIsFalse_DoesNotCreateFile()
    {
        var file = CreatePrimaryFile(path: "scripts/placeholder.cs", content: string.Empty);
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
    public async Task OpenFileAsync_WhenCurrentDocumentIsDirty_OpensInNewTabAndKeepsCurrentDocument()
    {
        var file = CreatePrimaryFile(path: "new.txt", content: "new content");
        await using var session = new GameSession(new FakeGame(file));
        var dialogs = new FakeUserDialogService(false);
        var viewModel = new EditorViewModel(dialogs, session);
        var current = viewModel.SelectedDocument;
        current.SetDocument("current.txt", "original");
        current.Text = "modified";
        current.FilePath = "current.txt";

        var opened = await viewModel.OpenFileAsync("new.txt");

        Assert.True(opened);
        Assert.Equal(0, dialogs.ConfirmCount);
        Assert.Equal(2, viewModel.Documents.Count);
        Assert.Same(current, viewModel.Documents[0]);
        Assert.Equal("modified", viewModel.Documents[0].Text);
        Assert.True(viewModel.Documents[0].IsDirty);
        Assert.Equal("new.txt", viewModel.SelectedDocument.DocumentName);
        Assert.Equal("new content", viewModel.SelectedDocument.Text);
    }

    [Fact]
    public async Task OpenFileAsync_AlreadyOpenFile_ActivatesExistingTabWithoutDuplicating()
    {
        var game = new FakeGame(CreatePrimaryFile());
        game.AddFile("other.txt", "other content");
        await using var session = new GameSession(game);
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session);

        Assert.True(await viewModel.OpenFileAsync("notes.txt"));
        var notesDocument = viewModel.SelectedDocument;
        Assert.True(await viewModel.OpenFileAsync("other.txt"));
        Assert.True(await viewModel.OpenFileAsync("notes.txt"));

        Assert.Equal(3, viewModel.Documents.Count);
        Assert.Same(notesDocument, viewModel.SelectedDocument);
    }

    [Fact]
    public async Task CloseDocumentCommand_WhenDirtyAndDeclined_KeepsDocument()
    {
        var dialogs = new FakeUserDialogService(confirmResult: false);
        var viewModel = new EditorViewModel(dialogs);
        var document = viewModel.SelectedDocument;
        document.SetDocument("notes.txt", "content");
        document.Text = "modified";

        await viewModel.CloseDocumentCommand.ExecuteAsync(document);

        Assert.Contains(document, viewModel.Documents);
        Assert.True(document.IsDirty);
    }

    [Fact]
    public async Task CloseDocumentCommand_WhenDirtyAndConfirmed_RemovesDocumentAndSelectsNeighbour()
    {
        var game = new FakeGame(CreatePrimaryFile());
        game.AddFile("other.txt", "other content");
        await using var session = new GameSession(game);
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session);
        Assert.True(await viewModel.OpenFileAsync("notes.txt"));
        var notesDocument = viewModel.SelectedDocument;
        Assert.True(await viewModel.OpenFileAsync("other.txt"));
        var otherDocument = viewModel.SelectedDocument;
        notesDocument.Text = "modified";

        await viewModel.CloseDocumentCommand.ExecuteAsync(notesDocument);

        Assert.DoesNotContain(notesDocument, viewModel.Documents);
        Assert.Same(otherDocument, viewModel.SelectedDocument);
    }

    [Fact]
    public async Task CloseDocumentCommand_WhenLastDocument_CreatesCleanUntitled()
    {
        var viewModel = CreateViewModel();
        var only = viewModel.SelectedDocument;

        await viewModel.CloseDocumentCommand.ExecuteAsync(only);

        var replacement = Assert.Single(viewModel.Documents);
        Assert.NotSame(only, replacement);
        Assert.Same(replacement, viewModel.SelectedDocument);
        Assert.Equal("Untitled", replacement.DocumentName);
        Assert.False(replacement.IsDirty);
    }

    [Fact]
    public async Task OpenFileCommand_WhenSessionChangesDuringRead_KeepsCurrentDocument()
    {
        var file = CreatePrimaryFile();
        var originalGame = new FakeGame(file);
        var replacementGame = new FakeGame(file);
        var session = new GameSession(originalGame);
        originalGame.OnFileQuery = () => session.ReplaceAsync(replacementGame).AsTask();
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session);
        viewModel.SelectedDocument.FilePath = "notes.txt";

        await viewModel.OpenFileCommand.ExecuteAsync(null);

        Assert.Equal("Untitled", viewModel.SelectedDocument.DocumentName);
        Assert.Empty(viewModel.SelectedDocument.Text);
        Assert.Single(viewModel.Documents);
        Assert.Contains(dialogs.Errors, message => message.Contains("session changed", StringComparison.OrdinalIgnoreCase));

        await session.DisposeAsync();
    }

    [Fact]
    public async Task RamMeasurement_AfterDebounceDelay_AppliesCostBreakdownAndDiagnostics()
    {
        var launcher = new FakeScriptLauncher
        {
            MeasureHandler = (_, _, _) => Task.FromResult(ScriptRamResult.Success(
                3.5,
                [
                    new ScriptRamCostEntry("Base cost", 1.6),
                    new ScriptRamCostEntry("nb.HackAsync", 1.7),
                    new ScriptRamCostEntry("nb.ScanAsync", 0.2)
                ]))
        };
        await using var session = new GameSession(new FakeGame(CreatePrimaryFile()));
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session, launcher);
        var delays = new List<TimeSpan>();
        viewModel.RamDelay = (delay, _) =>
        {
            delays.Add(delay);
            return Task.CompletedTask;
        };

        viewModel.SelectedDocument.Text = "await nb.HackAsync(); await nb.ScanAsync();";

        await WaitForConditionAsync(() => viewModel.SelectedDocument.RamCost == 3.5);

        Assert.Contains(TimeSpan.FromMilliseconds(500), delays);
        Assert.Equal($"RAM {3.5:F2} GB", viewModel.SelectedDocument.RamDisplay);
        Assert.Equal(
            ["Base cost", "nb.HackAsync", "nb.ScanAsync"],
            viewModel.SelectedDocument.RamBreakdown.Select(entry => entry.Label));
        Assert.Empty(viewModel.SelectedDocument.Diagnostics);
        Assert.False(viewModel.SelectedDocument.IsRamStale);
    }

    [Fact]
    public async Task RamMeasurement_WhenTextChangesDuringMeasurement_DiscardsStaleResult()
    {
        var firstMeasurementGate = new TaskCompletionSource<ScriptRamResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var launcher = new FakeScriptLauncher
        {
            MeasureHandler = (_, _, source) => string.Equals(source, "await nb.HackAsync();", StringComparison.Ordinal)
                ? firstMeasurementGate.Task
                : Task.FromResult(ScriptRamResult.Success(3.5))
        };
        await using var session = new GameSession(new FakeGame(CreatePrimaryFile()));
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session, launcher);
        viewModel.RamDelay = static (_, _) => Task.CompletedTask;
        var document = viewModel.SelectedDocument;

        document.Text = "await nb.HackAsync();";
        await WaitForConditionAsync(() => launcher.Measurements.Count == 1);

        document.Text = "await nb.HackAsync(); await nb.ScanAsync();";
        await WaitForConditionAsync(() => document.RamCost == 3.5);

        firstMeasurementGate.SetResult(ScriptRamResult.Success(1.7));
        await WaitForConditionAsync(() => launcher.Measurements.Count >= 2);
        // Give the stale completion a chance to (incorrectly) overwrite the current value.
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(3.5, document.RamCost);
        Assert.Equal(
            ["await nb.HackAsync();", "await nb.HackAsync(); await nb.ScanAsync();"],
            launcher.Measurements.Select(measurement => measurement.Source));
    }

    [Fact]
    public async Task RamMeasurement_WhenCompilationFails_KeepsLastCostMarksStaleAndShowsDiagnostics()
    {
        var diagnostic = new ScriptRamDiagnostic(
            "CS0117",
            "'IScriptApi' does not contain a definition for 'NoSuchMethod'",
            ScriptRamDiagnosticSeverity.Error,
            "notes.txt",
            1,
            3);
        var launcher = new FakeScriptLauncher
        {
            MeasureHandler = (_, _, source) => Task.FromResult(
                source.Contains("NoSuchMethod", StringComparison.Ordinal)
                    ? ScriptRamResult.Failure("Compilation failed.", sourceDiagnostics: [diagnostic])
                    : ScriptRamResult.Success(1.7))
        };
        await using var session = new GameSession(new FakeGame(CreatePrimaryFile()));
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session, launcher);
        viewModel.RamDelay = static (_, _) => Task.CompletedTask;
        var document = viewModel.SelectedDocument;

        document.Text = "await nb.HackAsync();";
        await WaitForConditionAsync(() => document.RamCost == 1.7);

        document.Text = "nb.NoSuchMethod();";

        await WaitForConditionAsync(() => document.Diagnostics.Count == 1);
        Assert.Equal(1.7, document.RamCost);
        Assert.True(document.IsRamStale);
        Assert.Same(diagnostic, document.Diagnostics[0]);
        Assert.Equal(1, viewModel.ErrorCount);
    }

    [Fact]
    public async Task RunFileCommand_WhenDocumentIsClean_LogsLifecycleWithoutDuplicatingTerminalOutput()
    {
        var game = new FakeGame(CreatePrimaryFile());
        await using var session = new GameSession(game);
        var launcher = new FakeScriptLauncher();
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorViewModel(dialogs, session, launcher);
        Assert.True(await viewModel.OpenFileAsync("notes.txt"));

        await viewModel.RunFileCommand.ExecuteAsync(null);

        var start = Assert.Single(launcher.Starts);
        Assert.Equal("home", start.Hostname);
        Assert.Equal("notes.txt", start.Filename);
        Assert.Equal(1, start.Threads);

        var info = new ScriptProcessInfo(7, "notes.txt", [], 1, "home", ScriptProcessState.Running, 3.5);
        launcher.RaiseStarted(info);
        launcher.RaiseOutput(7, "hello from script");
        launcher.RaiseOutput(99, "other script output");
        launcher.RaiseCompleted(info);

        Assert.DoesNotContain(viewModel.OutputLines, line => line.Contains("hello from script", StringComparison.Ordinal));
        Assert.Contains(viewModel.OutputLines, line => line.Contains("pid 7 completed", StringComparison.Ordinal));
        Assert.DoesNotContain(viewModel.OutputLines, line => line.Contains("other script output", StringComparison.Ordinal));
        Assert.Empty(dialogs.Errors);
    }

    [Fact]
    public async Task RunFileCommand_WhenDocumentIsDirty_SavesBeforeStarting()
    {
        var game = new FakeGame(CreatePrimaryFile());
        await using var session = new GameSession(game);
        var launcher = new FakeScriptLauncher();
        var viewModel = new EditorViewModel(new FakeUserDialogService(true), session, launcher);
        Assert.True(await viewModel.OpenFileAsync("notes.txt"));
        viewModel.SelectedDocument.Text = "updated";

        await viewModel.RunFileCommand.ExecuteAsync(null);

        Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Single(launcher.Starts);
        Assert.False(viewModel.SelectedDocument.IsDirty);
    }

    private static EditorFileResult CreatePrimaryFile(string path = "notes.txt", string content = "loaded content") =>
        new(
            "00000000-0000-0000-0000-000000000001",
            "home",
            path,
            content,
            DateTimeOffset.UnixEpoch);

    private static EditorViewModel CreateViewModel() => new(new FakeUserDialogService(true));

    private static async Task WaitForConditionAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    private sealed class FakeUserDialogService(bool confirmResult) : IUserDialogService
    {
        public List<string> Errors { get; } = [];

        public int ConfirmCount { get; private set; }

        public string? InformationTitle { get; private set; }

        public string? InformationMessage { get; private set; }

        public Task<bool> ConfirmAsync(string title, string message)
        {
            ConfirmCount++;
            return Task.FromResult(confirmResult);
        }

        public Task ShowInformationAsync(string title, string message)
        {
            InformationTitle = title;
            InformationMessage = message;
            return Task.CompletedTask;
        }
        public Task ShowErrorAsync(string title, string message)
        {
            Errors.Add(message);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeScriptLauncher : IScriptLauncher
    {
        public Func<string?, string, string, Task<ScriptRamResult>>? MeasureHandler { get; set; }

        public List<(string Hostname, string Filename, IReadOnlyList<string> Args, int Threads)> Starts { get; } = [];

        public List<(string? Hostname, string Filename, string Source)> Measurements { get; } = [];

        public event Action<ScriptProcessInfo>? ProcessStarted;
        public event Action<ScriptProcessInfo>? ProcessCompleted;
        public event Action<ScriptProcessInfo, Exception>? ProcessFailed;
        public event Action<ScriptProcessInfo>? ProcessTerminated;
        public event Action<int, string>? ProcessOutput;

        public void RaiseStarted(ScriptProcessInfo info) => ProcessStarted?.Invoke(info);

        public void RaiseCompleted(ScriptProcessInfo info) => ProcessCompleted?.Invoke(info);

        public void RaiseOutput(int pid, string line) => ProcessOutput?.Invoke(pid, line);

        public void RaiseFailed(ScriptProcessInfo info, Exception exception) => ProcessFailed?.Invoke(info, exception);
        public void RaiseTerminated(ScriptProcessInfo info) => ProcessTerminated?.Invoke(info);

        public Task<ScriptStartResult> StartAsync(string hostname, string filename, IReadOnlyList<string> args, int threads, CancellationToken cancellationToken = default)
        {
            Starts.Add((hostname, filename, args, threads));
            return Task.FromResult(ScriptStartResult.Success(7));
        }

        public Task<ScriptRamResult> MeasureRamAsync(string hostname, string filename, CancellationToken cancellationToken = default) =>
            Task.FromResult(ScriptRamResult.Failure("Not used in editor tests."));

        public Task<ScriptRamResult> MeasureRamForSourceAsync(string? hostname, string filename, string source, CancellationToken cancellationToken = default)
        {
            Measurements.Add((hostname, filename, source));
            return MeasureHandler?.Invoke(hostname, filename, source)
                ?? Task.FromResult(ScriptRamResult.Success(1.6));
        }

        public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) => [];

        public bool Kill(int pid) => false;

        public int KillAll() => 0;

        public bool ScriptRunning(string filename, string hostname) => false;

        public Task<double> GetScriptRamAsync(string filename, string hostname, CancellationToken cancellationToken = default) =>
            Task.FromResult(0d);

        public double GetUsedRam(string hostname) => 4.2;

        public double GetUsedRam(Guid serverId) => 4.2;
    }

    private sealed class FakeGame(EditorFileResult file) : IGame, IGameQueries
    {
        private readonly Dictionary<string, string> additionalFiles = new(StringComparer.Ordinal);

        public Action? OnFileQuery { get; set; }

        public string CurrentDirectory { get; set; } = string.Empty;

        public bool FileExists { get; set; } = true;

        public Dictionary<string, IReadOnlyList<DirectoryEntryView>> DirectoryListings { get; } = new(StringComparer.Ordinal);

        public string? LastQueriedPath { get; private set; }

        public object? LastSubmittedCommand { get; private set; }

        public GameDynamicView Current => null!;
        public IObservable<GameDynamicView> Views => null!;
        public IObservable<GameEvent> Events => null!;
        public GameClock Clock => null!;

        public void AddFile(string path, string content) => additionalFiles[path] = content;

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

        public Task<TResult> QueryAsync<TResult>(
            IGameQuery<TResult> query,
            CancellationToken cancellationToken = default)
        {
            var serverId = Guid.Parse(file.ServerId);
            object result = query switch
            {
                GetPlayerProfileQuery => new PlayerProfileView(
                    serverId,
                    serverId,
                    CurrentDirectory,
                    ImmutableArray.Create(serverId)),
                GetFileContentQuery fileQuery => FileExists ? ReadFile(fileQuery) : null!,
                GetDirectoryListingQuery listingQuery => new DirectoryListingView(
                    listingQuery.ServerId,
                    listingQuery.Directory,
                    ImmutableArray.CreateRange(
                        DirectoryListings.GetValueOrDefault(listingQuery.Directory, []))),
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

            return Task.FromResult((TResult)result);
        }

        private FileContentView ReadFile(GetFileContentQuery query)
        {
            OnFileQuery?.Invoke();
            LastQueriedPath = query.Path;
            var content = additionalFiles.GetValueOrDefault(query.Path, file.Content);
            var path = additionalFiles.ContainsKey(query.Path) ? query.Path : file.Path;
            return new FileContentView(
                query.ServerId,
                path,
                content,
                DateTimeOffset.UnixEpoch,
                file.ModifiedAt);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
