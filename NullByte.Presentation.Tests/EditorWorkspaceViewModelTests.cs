using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Scripting;
using NullByte.ViewModels.Editor;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class EditorWorkspaceViewModelTests
{
    [Fact]
    public async Task OpenFileAsync_WhenFileOpenedTwice_KeepsSingleTab()
    {
        await using var harness = await CreateHarnessAsync();

        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        var first = harness.ViewModel.ActiveDocument;
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));

        Assert.Single(harness.ViewModel.Documents);
        Assert.Same(first, harness.ViewModel.ActiveDocument);
    }

    [Fact]
    public async Task CloseDocument_WhenActiveTabClosed_ActivatesNeighbour()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/util.cs"));
        var middle = harness.ViewModel.Documents[1];
        harness.ViewModel.ActiveDocument = middle;

        await harness.ViewModel.CloseDocumentCommand.ExecuteAsync(middle);

        Assert.Equal(2, harness.ViewModel.Documents.Count);
        Assert.Equal("util.cs", harness.ViewModel.ActiveDocument!.FileName);
    }

    [Fact]
    public async Task CloseDocument_WhenDirtyAndDiscardDeclined_KeepsTab()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        document.Text = "modified";
        harness.Dialogs.ConfirmResult = false;

        await harness.ViewModel.CloseDocumentCommand.ExecuteAsync(document);

        Assert.Single(harness.ViewModel.Documents);
        Assert.Same(document, harness.ViewModel.ActiveDocument);
    }

    [Fact]
    public async Task SaveActive_WhenUntitled_ShowsSaveAsBarThenConfirmSavesAsTxt()
    {
        await using var harness = await CreateHarnessAsync();
        harness.ViewModel.NewDocumentCommand.Execute(null);
        var document = harness.ViewModel.ActiveDocument!;
        document.Text = "plain content";

        await harness.ViewModel.SaveActiveCommand.ExecuteAsync(null);

        Assert.True(harness.ViewModel.IsSaveAsVisible);
        Assert.Null(harness.Game.LastSubmittedCommand);

        harness.ViewModel.SaveAsPath = "notes2.txt";
        await harness.ViewModel.ConfirmSaveAsCommand.ExecuteAsync(null);

        Assert.False(harness.ViewModel.IsSaveAsVisible);
        Assert.Equal("notes2.txt", document.Path);
        Assert.False(document.IsScript);
        Assert.Equal("Plain Text", document.LanguageName);
        Assert.Equal("plain content", harness.Game.ReadFile("notes2.txt"));
        Assert.False(document.IsDirty);
    }

    [Fact]
    public async Task ConfirmCloseAsync_WhenNoDirtyDocuments_ReturnsTrueWithoutPrompt()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));

        var mayClose = await harness.ViewModel.ConfirmCloseAsync();

        Assert.True(mayClose);
        Assert.Equal(0, harness.Dialogs.ConfirmCount);
    }

    [Fact]
    public async Task ConfirmCloseAsync_WhenDirtyAndDeclined_ReturnsFalse()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        harness.ViewModel.ActiveDocument!.Text = "modified";
        harness.Dialogs.ConfirmResult = false;

        var mayClose = await harness.ViewModel.ConfirmCloseAsync();

        Assert.False(mayClose);
        Assert.Equal(1, harness.Dialogs.ConfirmCount);
    }

    [Fact]
    public async Task ConfirmCloseAsync_WhenDirtyAndConfirmed_ReturnsTrue()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        harness.ViewModel.ActiveDocument!.Text = "modified";
        harness.Dialogs.ConfirmResult = true;

        var mayClose = await harness.ViewModel.ConfirmCloseAsync();

        Assert.True(mayClose);
    }

    [Fact]
    public async Task TerminalEditRequest_OpensTabAndNavigatesToEditor()
    {
        await using var harness = await CreateHarnessAsync();
        harness.TerminalSession.SubmitCommand("edit notes.txt");
        for (var i = 0; i < 200 && harness.ViewModel.Documents.Count == 0; i++)
            await Task.Yield();

        Assert.Single(harness.ViewModel.Documents);
        Assert.Equal("notes.txt", harness.ViewModel.ActiveDocument!.FileName);
        Assert.Contains(typeof(EditorWorkspaceViewModel), harness.Navigation.NavigatedTo);
    }

    private static async Task<Harness> CreateHarnessAsync()
    {
        var game = new FakeEditorGame();
        var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var navigation = new FakeNavigationService();
        var terminalSession = new TerminalSession(new EditDispatch());
        var terminal = new TerminalViewModel(terminalSession);
        var debugHost = new FakeScriptHost();
        var debug = new DebugViewModel(session, debugHost, terminalSession, navigation);
        var viewModel = new EditorWorkspaceViewModel(dialogs, session, navigation, terminal, debug);
        await Task.CompletedTask;
        return new Harness(game, session, dialogs, navigation, terminalSession, viewModel);
    }

    private sealed record Harness(
        FakeEditorGame Game,
        GameSession Session,
        FakeUserDialogService Dialogs,
        FakeNavigationService Navigation,
        TerminalSession TerminalSession,
        EditorWorkspaceViewModel ViewModel) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Session.DisposeAsync();
    }

    private sealed class EditDispatch : ICommandDispatcher
    {
        public TerminalOperationProgress? ActiveOperation => null;

        public event Action<TerminalOperationProgress?>? OperationProgressChanged
        {
            add { }
            remove { }
        }

        public event Action<TerminalOutputEntry>? OutputProduced
        {
            add { }
            remove { }
        }

        public TerminalResult Dispatch(string command)
        {
            var parts = command.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
            return parts is ["edit", var path]
                ? TerminalResult.OpenFileInEditor(path)
                : TerminalResult.Continue();
        }

        public Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default) =>
            Task.FromResult(new CompletionResult(0, 0, []));
    }
}
