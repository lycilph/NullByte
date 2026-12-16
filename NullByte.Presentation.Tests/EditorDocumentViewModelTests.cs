using NullByte.Core.Files;
using NullByte.Core.GameRuntime;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.ViewModels.Editor;

namespace NullByte.Presentation.Tests;

public sealed class EditorDocumentViewModelTests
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
    public void MarkSaved_WhenDocumentChangesAfterSavedSnapshot_RemainsDirty()
    {
        var viewModel = CreateViewModel();
        viewModel.SetDocument("notes.txt", "original");
        viewModel.Text = "saved snapshot";

        viewModel.MarkSaved("saved snapshot");
        viewModel.Text = "newer edit";

        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public void SizeBytes_WhenTextContainsNonAscii_CountsUtf8Bytes()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("notes.txt", "héllo");

        Assert.Equal(6, viewModel.SizeBytes);
    }

    [Fact]
    public void IsScript_WhenPathIsTxt_StaysPlainWithPlainTextLanguage()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("notes.txt", "plain");

        Assert.False(viewModel.IsScript);
        Assert.Equal("Plain Text", viewModel.LanguageName);
        Assert.Equal("TXT", viewModel.BadgeText);
    }

    [Fact]
    public void IsScript_WhenPathIsCx_IsScriptWithCxBadgeAndCSharpLanguage()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("tool.cx", "await nb.Server.HackAsync();");

        Assert.True(viewModel.IsScript);
        Assert.Equal("C#", viewModel.LanguageName);
        Assert.Equal("CX", viewModel.BadgeText);
    }

    [Fact]
    public void IsScript_WhenPathIsCsUppercase_IsScriptWithCSharpLanguage()
    {
        var viewModel = CreateViewModel();

        viewModel.SetDocument("TOOL.CS", "class Tool {}");

        Assert.True(viewModel.IsScript);
        Assert.Equal("C#", viewModel.LanguageName);
    }

    [Fact]
    public async Task OpenAsync_WithRelativePath_ResolvesAgainstWorkingDirectory()
    {
        var game = new FakeEditorGame { CurrentDirectory = "scripts" };
        await using var session = new GameSession(game);
        var viewModel = new EditorDocumentViewModel(new FakeUserDialogService(true), session);

        var opened = await viewModel.OpenAsync("init.cs");

        Assert.True(opened);
        Assert.Equal("scripts/init.cs", game.LastQueriedPath);
        Assert.Equal("await nb.Server.HackAsync();", viewModel.Text);
        Assert.True(viewModel.IsScript);
    }

    [Fact]
    public async Task OpenAsync_WithAbsolutePath_OpensFromServerRoot()
    {
        var game = new FakeEditorGame { CurrentDirectory = "other" };
        await using var session = new GameSession(game);
        var viewModel = new EditorDocumentViewModel(new FakeUserDialogService(true), session);

        var opened = await viewModel.OpenAsync("/scripts/init.cs");

        Assert.True(opened);
        Assert.Equal("scripts/init.cs", game.LastQueriedPath);
    }

    [Fact]
    public async Task OpenAsync_WhenFileDoesNotExistAndCreateIfMissingIsTrue_CreatesAndOpensEmptyFile()
    {
        var game = new FakeEditorGame { CurrentDirectory = "scripts" };
        await using var session = new GameSession(game);
        var viewModel = new EditorDocumentViewModel(new FakeUserDialogService(true), session);

        var opened = await viewModel.OpenAsync("new.cs", createIfMissing: true);

        Assert.True(opened);
        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal(EditorFileOperation.Write, command.Operation);
        Assert.Equal("new.cs", command.Path);
        Assert.Equal(string.Empty, command.Content);
        Assert.Equal("scripts/new.cs", viewModel.Path);
        Assert.Empty(viewModel.Text);
        Assert.False(viewModel.IsDirty);

        viewModel.Text = "class NewFile {}";
        var outcome = await viewModel.SaveAsync();

        Assert.Equal(EditorSaveOutcome.Saved, outcome);
        var saveCommand = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal("/scripts/new.cs", saveCommand.Path);
        Assert.Equal("class NewFile {}", saveCommand.Content);
        Assert.False(viewModel.IsDirty);
        Assert.Equal("class NewFile {}", game.ReadFile("scripts/new.cs"));
    }

    [Fact]
    public async Task OpenAsync_WhenFileDoesNotExistAndCreateIfMissingIsFalse_DoesNotCreateFile()
    {
        var game = new FakeEditorGame { CurrentDirectory = "scripts" };
        await using var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorDocumentViewModel(dialogs, session);

        var opened = await viewModel.OpenAsync("new.cs");

        Assert.False(opened);
        Assert.Null(game.LastSubmittedCommand);
        Assert.Contains(dialogs.Errors, message => message.Contains("File not found", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OpenAsync_WhenSessionChangesDuringRead_KeepsCurrentDocumentEmpty()
    {
        var originalGame = new FakeEditorGame();
        var replacementGame = new FakeEditorGame();
        var session = new GameSession(originalGame);
        originalGame.OnQuery = () => session.ReplaceAsync(replacementGame).AsTask();
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorDocumentViewModel(dialogs, session);

        var opened = await viewModel.OpenAsync("notes.txt");

        Assert.False(opened);
        Assert.Equal("Untitled", viewModel.DocumentName);
        Assert.Empty(viewModel.Text);
        Assert.Contains(dialogs.Errors, message => message.Contains("session changed", StringComparison.OrdinalIgnoreCase));

        await session.DisposeAsync();
    }

    [Fact]
    public async Task SaveAsync_WhenSavingOpenedFileOnSameServer_Succeeds()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var viewModel = new EditorDocumentViewModel(dialogs, session);

        Assert.True(await viewModel.OpenAsync("notes.txt"));
        viewModel.Text = "updated content";
        var outcome = await viewModel.SaveAsync();

        Assert.Equal(EditorSaveOutcome.Saved, outcome);
        Assert.Empty(dialogs.Errors);
        Assert.False(viewModel.IsDirty);
        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal("/notes.txt", command.Path);
        Assert.Equal(FakeEditorGame.ServerId.ToString(), command.ExpectedServerId);
        Assert.NotNull(command.ExpectedModifiedAt);
        Assert.False(command.MustNotExist);
        Assert.Equal("updated content", game.ReadFile("notes.txt"));
    }


    [Fact]
    public async Task SaveAsync_WhenDocumentChangesWhileWriteIsPending_RemainsDirty()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new EditorDocumentViewModel(new FakeUserDialogService(true), session);
        Assert.True(await viewModel.OpenAsync("notes.txt"));

        viewModel.Text = "saved snapshot";
        var queryStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseQuery = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        game.OnQuery = async () =>
        {
            queryStarted.TrySetResult();
            await releaseQuery.Task;
        };

        var saveTask = viewModel.SaveAsync();
        await queryStarted.Task.WaitAsync(TestContext.Current.CancellationToken);
        viewModel.Text = "newer edits";
        releaseQuery.SetResult();

        var outcome = await saveTask;

        Assert.Equal(EditorSaveOutcome.Saved, outcome);
        Assert.Equal("saved snapshot", game.ReadFile("notes.txt"));
        Assert.Equal("newer edits", viewModel.Text);
        Assert.True(viewModel.IsDirty);
    }

    [Fact]
    public async Task SaveAsync_WhenUntitledAndNoPathGiven_NeedsSaveAs()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = EditorDocumentViewModel.CreateUntitled(new FakeUserDialogService(true), session, "Untitled");
        viewModel.Text = "hello";

        var outcome = await viewModel.SaveAsync();

        Assert.Equal(EditorSaveOutcome.NeedsSaveAs, outcome);
        Assert.Null(game.LastSubmittedCommand);
    }

    [Fact]
    public async Task SaveAsync_WhenSavingUntitledAsTxt_RemainsPlainDocument()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = EditorDocumentViewModel.CreateUntitled(new FakeUserDialogService(true), session, "Untitled");
        viewModel.Text = "plain content";

        var outcome = await viewModel.SaveAsync("notes2.txt");

        Assert.Equal(EditorSaveOutcome.Saved, outcome);
        Assert.Equal("notes2.txt", viewModel.Path);
        Assert.True(Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand).MustNotExist);
        Assert.False(viewModel.IsScript);
        Assert.Equal("Plain Text", viewModel.LanguageName);
        Assert.Equal("plain content", game.ReadFile("notes2.txt"));
    }

    [Fact]
    public async Task SaveAsync_WhenSavingUntitledAsCs_BecomesScriptDocument()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = EditorDocumentViewModel.CreateUntitled(new FakeUserDialogService(true), session, "Untitled");
        viewModel.Text = "class Tool {}";

        var outcome = await viewModel.SaveAsync("scripts/tool.cs");

        Assert.Equal(EditorSaveOutcome.Saved, outcome);
        Assert.True(viewModel.IsScript);
        Assert.Equal("C#", viewModel.LanguageName);
        Assert.Equal("scripts/tool.cs", viewModel.Path);
    }

    [Fact]
    public async Task SaveAsync_WhenSessionChangedSinceOpen_NeedsSaveAsUntilPathGiven()
    {
        var originalGame = new FakeEditorGame();
        await using var session = new GameSession(originalGame);
        var viewModel = new EditorDocumentViewModel(new FakeUserDialogService(true), session);
        Assert.True(await viewModel.OpenAsync("notes.txt"));

        var replacementGame = new FakeEditorGame();
        await session.ReplaceAsync(replacementGame);
        viewModel.Text = "edited in new session";

        var inPlace = await viewModel.SaveAsync();
        var asCopy = await viewModel.SaveAsync("copy.txt");

        Assert.Equal(EditorSaveOutcome.NeedsSaveAs, inPlace);
        Assert.Equal(EditorSaveOutcome.Saved, asCopy);
        Assert.Equal("copy.txt", viewModel.Path);
        Assert.Equal("edited in new session", replacementGame.ReadFile("copy.txt"));
    }

    [Fact]
    public async Task OpenAsync_WithTargetServer_KeepsOriginReferenceAndSavesBackToIt()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new EditorDocumentViewModel(new FakeUserDialogService(true), session);

        Assert.True(await viewModel.OpenAsync("/scripts/init.cs", targetServerId: FakeEditorGame.OtherServerId));
        Assert.Equal(FakeEditorGame.OtherServerId, viewModel.OriginServerGuid);
        Assert.Equal("other", viewModel.Hostname);
        Assert.Equal("other:init.cs", viewModel.TabTitle);

        viewModel.Text = "edited remotely";
        var outcome = await viewModel.SaveAsync();

        Assert.Equal(EditorSaveOutcome.Saved, outcome);
        var command = Assert.IsType<EditorFileCommand>(game.LastSubmittedCommand);
        Assert.Equal(FakeEditorGame.OtherServerId, command.TargetServerId);
        Assert.Equal("/scripts/init.cs", command.Path);
    }

    [Fact]
    public async Task TabTitle_WhenOpenedFromCurrentServer_ShowsServerAndFileName()
    {
        var game = new FakeEditorGame();
        await using var session = new GameSession(game);
        var viewModel = new EditorDocumentViewModel(new FakeUserDialogService(true), session);

        Assert.True(await viewModel.OpenAsync("notes.txt"));

        Assert.Equal("home:notes.txt", viewModel.TabTitle);
    }

    [Fact]
    public void RunThreads_WhenSetBelowOne_ClampsToOne()
    {
        var viewModel = CreateViewModel();

        viewModel.RunThreads = 0;

        Assert.Equal(1, viewModel.RunThreads);
    }

    [Fact]
    public void IncreaseRunThreadsCommand_IncrementsThreadCount()
    {
        var viewModel = CreateViewModel();

        viewModel.IncreaseRunThreadsCommand.Execute(null);

        Assert.Equal(2, viewModel.RunThreads);
        Assert.True(viewModel.DecreaseRunThreadsCommand.CanExecute(null));
    }

    [Fact]
    public void DecreaseRunThreadsCommand_WhenAtOne_StaysAtOneAndIsDisabled()
    {
        var viewModel = CreateViewModel();

        Assert.False(viewModel.DecreaseRunThreadsCommand.CanExecute(null));
        viewModel.RunThreads = 3;
        viewModel.DecreaseRunThreadsCommand.Execute(null);
        viewModel.DecreaseRunThreadsCommand.Execute(null);
        viewModel.DecreaseRunThreadsCommand.Execute(null);

        Assert.Equal(1, viewModel.RunThreads);
        Assert.False(viewModel.DecreaseRunThreadsCommand.CanExecute(null));
    }

    [Fact]
    public void Text_WhenBufferChanges_ClearsDiagnosticsFromPreviousSource()
    {
        var viewModel = CreateViewModel();
        viewModel.SetDocument("scripts/init.cs", "class Initial {}");
        viewModel.SetDiagnostics(
        [
            new NullByte.Core.Scripting.ScriptDiagnosticInfo(
                "CS1002", "; expected", NullByte.Core.Scripting.ScriptDiagnosticSeverity.Error,
                1, 5, "scripts/init.cs")
        ]);
        viewModel.SetRamDiagnostics(
        [
            new NullByte.Core.Scripting.ScriptDiagnosticInfo(
                "NB1001", "include missing", NullByte.Core.Scripting.ScriptDiagnosticSeverity.Error,
                2, 1, "scripts/init.cs")
        ]);
        Assert.Equal(2, viewModel.Diagnostics.Count);

        viewModel.Text = "class Updated {}";

        Assert.Empty(viewModel.Diagnostics);
    }

    private static EditorDocumentViewModel CreateViewModel() => new(new FakeUserDialogService(true));
}
