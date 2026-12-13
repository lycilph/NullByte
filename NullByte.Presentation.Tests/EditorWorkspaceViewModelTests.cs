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

    [Fact]
    public async Task RefreshRamAsync_WhenScriptActive_MeasuresScriptAndServerRam()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.UsedRamGb = 2.0;
        harness.Launcher.MeasureResult = NullByte.Core.Scripting.ScriptRamResult.Success(3.2);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));

        await harness.ViewModel.RefreshRamAsync();

        Assert.Equal("2.0 GB / 8.0 GB", harness.ViewModel.RamUsageText);
        Assert.Equal("25%", harness.ViewModel.RamPercentText);
        Assert.Equal("3.20 GB", harness.ViewModel.ScriptMemoryDisplay);
        Assert.Contains(("home", "scripts/init.cs"), harness.Launcher.MeasureCalls);
    }

    [Fact]
    public async Task OpenFileAsync_WhenCxScriptOpened_MeasuresRamOnActivation()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Game.AddFile("tool.cx", "await nb.HackAsync();");

        Assert.True(await harness.ViewModel.OpenFileAsync("/tool.cx"));
        for (var i = 0; i < 200 && harness.Launcher.MeasureCalls.Count == 0; i++)
            await Task.Yield();

        Assert.Contains(("home", "tool.cx"), harness.Launcher.MeasureCalls);
        for (var i = 0; i < 200 && harness.ViewModel.ScriptMemoryDisplay == "—"; i++)
            await Task.Yield();
        Assert.Equal("1.60 GB", harness.ViewModel.ScriptMemoryDisplay);
    }

    [Fact]
    public async Task RefreshRamAsync_WhenPlainTextActive_NeverMeasuresScript()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));

        await harness.ViewModel.RefreshRamAsync();

        Assert.Empty(harness.Launcher.MeasureCalls);
        Assert.Equal("—", harness.ViewModel.ScriptMemoryDisplay);
        Assert.Empty(harness.Launcher.StartCalls);
    }

    [Fact]
    public async Task RunOrStop_WhenDirtyScript_SavesBeforeStarting()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        harness.ViewModel.ActiveDocument!.Text = "await nb.HackAsync(); // edited";
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Success(7);

        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        Assert.Equal("await nb.HackAsync(); // edited", harness.Game.ReadFile("scripts/init.cs"));
        Assert.Contains(("home", "scripts/init.cs", 1), harness.Launcher.StartCalls);
        Assert.Equal("Stop Script", harness.ViewModel.RunStopText);
        Assert.Contains(harness.ViewModel.OutputLines, line => line.Contains("PID 7"));
    }

    [Fact]
    public async Task RunOrStop_WhenRunningAgain_StopsLaunchedProcess()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Success(9);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        Assert.Contains(9, harness.Launcher.KillCalls);
        Assert.Single(harness.Launcher.StartCalls);
    }

    [Fact]
    public async Task RunOrStop_WhenStartFails_StoresDiagnosticsOnDocumentAndShowsProblems()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Failure(
            "compile failed",
            ["scripts/init.cs(1,5): error CS1002: ; expected"]);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));

        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        var document = harness.ViewModel.ActiveDocument!;
        Assert.Single(document.Diagnostics);
        Assert.Equal("scripts/init.cs", document.Diagnostics[0].File);
        Assert.Equal(1, document.Diagnostics[0].Line);
        Assert.Equal(5, document.Diagnostics[0].Column);
        Assert.Equal(EditorBottomTab.Problems, harness.ViewModel.SelectedBottomTab);
        Assert.Equal(1, harness.ViewModel.ProblemsCount);
        Assert.Contains(harness.ViewModel.OutputLines, line => line.Contains("compile failed"));
    }

    [Fact]
    public async Task RunOrStop_WhenPlainTextActive_IsDisabledAndNeverStarts()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));

        Assert.False(harness.ViewModel.RunOrStopCommand.CanExecute(null));
        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        Assert.Empty(harness.Launcher.StartCalls);
        Assert.Equal("Only .cs/.cx scripts can be run", harness.ViewModel.RunToolTipText);
    }

    [Fact]
    public async Task Problems_WhenSwitchingFromBrokenScriptToText_HidesThenRestoresPerDocument()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Failure(
            "compile failed", ["scripts/init.cs(2,1): error CS1234: broken"]);
        harness.Launcher.MeasureResult = NullByte.Core.Scripting.ScriptRamResult.Failure(
            "compile failed", ["scripts/init.cs(2,1): error CS1234: broken"]);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        var script = harness.ViewModel.ActiveDocument!;
        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);
        Assert.Equal(1, harness.ViewModel.ProblemsCount);

        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        Assert.Equal(0, harness.ViewModel.ProblemsCount);

        harness.ViewModel.ActiveDocument = script;
        Assert.Equal(1, harness.ViewModel.ProblemsCount);
        Assert.Single(script.Diagnostics);
    }

    [Fact]
    public async Task ProcessFailed_WhenLaunchedProcessFails_ClearsRunningStateAndLogsOutput()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Success(11);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);
        Assert.Equal("Stop Script", harness.ViewModel.RunStopText);

        harness.Launcher.RaiseFailed(
            new NullByte.Core.Scripting.ScriptProcessInfo(
                11, "scripts/init.cs", [], 1, "home", NullByte.Core.Scripting.ScriptProcessState.Failed, 1.6),
            new InvalidOperationException("boom"));

        Assert.False(harness.ViewModel.IsActiveScriptRunning);
        Assert.Equal("Run Script", harness.ViewModel.RunStopText);
        Assert.Contains(harness.ViewModel.OutputLines, line => line.Contains("boom"));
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
        var launcher = new FakeScriptLauncher();
        var viewModel = new EditorWorkspaceViewModel(dialogs, session, navigation, terminal, debug, launcher);
        await Task.CompletedTask;
        return new Harness(game, session, dialogs, navigation, terminalSession, launcher, viewModel);
    }

    private sealed record Harness(
        FakeEditorGame Game,
        GameSession Session,
        FakeUserDialogService Dialogs,
        FakeNavigationService Navigation,
        TerminalSession TerminalSession,
        FakeScriptLauncher Launcher,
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
