using NullByte.Core.GameRuntime;
using NullByte.Core.Scripting;
using NullByte.Core.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Services;
using NullByte.Scripting;
using NullByte.ViewModels.Editor;
using NullByte.ViewModels.Shell;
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
    public async Task TerminalEditRequest_OpensTabAndRequestsShellNavigation()
    {
        await using var harness = await CreateHarnessAsync();
        var navigationRequests = 0;
        harness.ViewModel.NavigationRequested += () => navigationRequests++;
        harness.TerminalSession.SubmitCommand("edit notes.txt");
        for (var i = 0; i < 200 && (harness.ViewModel.Documents.Count == 0 || navigationRequests == 0); i++)
            await Task.Yield();

        Assert.Single(harness.ViewModel.Documents);
        Assert.Equal("notes.txt", harness.ViewModel.ActiveDocument!.FileName);
        Assert.Equal(1, navigationRequests);
    }

    [Fact]
    public async Task TemporaryEditorNavigation_ReturnsToExactOriginatingPageInstance()
    {
        await using var harness = await CreateHarnessAsync();
        var origin = new TrackingDisposable();
        harness.Navigation.NextViewModel = origin;
        var shell = new ShellViewModel(
            harness.Navigation,
            new FakeSettingsStore(),
            harness.Session,
            new DebugViewModel(harness.Session, harness.Navigation),
            harness.ViewModel);
        var editorPage = new object();
        harness.Navigation.NextViewModel = editorPage;

        harness.TerminalSession.SubmitCommand("edit notes.txt");
        await WaitForConditionAsync(() => ReferenceEquals(harness.Navigation.CurrentViewModel, editorPage));

        Assert.False(origin.IsDisposed);

        harness.ViewModel.ReturnToPreviousPageCommand.Execute(null);

        Assert.Same(origin, harness.Navigation.CurrentViewModel);
        Assert.Same(origin, shell.Current);
        Assert.False(origin.IsDisposed);
    }

    [Fact]
    public async Task TemporaryEditorNavigation_WhenDestinationIsAbandoned_DisposesOrigin()
    {
        await using var harness = await CreateHarnessAsync();
        var origin = new TrackingDisposable();
        harness.Navigation.NextViewModel = origin;
        _ = new ShellViewModel(
            harness.Navigation,
            new FakeSettingsStore(),
            harness.Session,
            new DebugViewModel(harness.Session, harness.Navigation),
            harness.ViewModel);
        harness.Navigation.NextViewModel = new object();

        harness.TerminalSession.SubmitCommand("edit notes.txt");
        await WaitForConditionAsync(() => harness.Navigation.CurrentViewModel is not TrackingDisposable);

        harness.Navigation.NavigateTo(new object());

        Assert.True(origin.IsDisposed);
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
        harness.Game.AddFile("tool.cx", "await nb.Server.HackAsync();");

        Assert.True(await harness.ViewModel.OpenFileAsync("/tool.cx"));
        for (var i = 0; i < 200 && harness.Launcher.MeasureCalls.Count == 0; i++)
            await Task.Yield();

        Assert.Contains(("home", "tool.cx"), harness.Launcher.MeasureCalls);
        for (var i = 0; i < 200 && harness.ViewModel.ScriptMemoryDisplay == "—"; i++)
            await Task.Yield();
        Assert.Equal("1.60 GB", harness.ViewModel.ScriptMemoryDisplay);
    }

    [Fact]
    public async Task RunThreads_WhenChanged_UpdatesScriptMemoryDisplayAndTooltip()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.MeasureResult = NullByte.Core.Scripting.ScriptRamResult.Success(
            2.1,
            breakdown:
            [
                new NullByte.Core.Scripting.ScriptRamComponentInfo("Base script cost", 1.6),
                new NullByte.Core.Scripting.ScriptRamComponentInfo("HackAsync()", 0.5),
            ]);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await harness.ViewModel.RefreshRamAsync();
        Assert.Equal("2.10 GB", harness.ViewModel.ScriptMemoryDisplay);

        harness.ViewModel.ActiveDocument!.RunThreads = 3;

        Assert.Equal("6.30 GB", harness.ViewModel.ScriptMemoryDisplay);
        Assert.Contains("Base script cost — 1.60 GB", harness.ViewModel.ScriptMemoryTooltip);
        Assert.Contains("HackAsync() — 0.50 GB", harness.ViewModel.ScriptMemoryTooltip);
        Assert.Contains("× 3 thread(s) = 6.30 GB", harness.ViewModel.ScriptMemoryTooltip);
    }

    [Fact]
    public async Task RefreshRamAsync_ListsRunningProcessesInPillTooltip()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.UsedRamGb = 3.2;
        harness.Launcher.RunningProcesses.Add(RunningInfo(31, "scripts/init.cs"));
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));

        await harness.ViewModel.RefreshRamAsync();

        Assert.Contains("scripts/init.cs (1 thread(s)) — 1.60 GB", harness.ViewModel.RamPillTooltip);
        Assert.Contains("Available: 4.80 GB", harness.ViewModel.RamPillTooltip);
    }

    [Fact]
    public async Task RunOrStop_WhenRequiredRamExceedsAvailable_IsDisabledWithWarning()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.UsedRamGb = 7.0;
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await harness.ViewModel.RefreshRamAsync();

        // 1.60 GB required (1 thread) vs 1.00 GB available (8 total - 7 used).
        Assert.True(harness.ViewModel.IsRunRamExceeded);
        Assert.False(harness.ViewModel.RunOrStopCommand.CanExecute(null));
        Assert.Contains("Not enough RAM on home: needs 1.60 GB, 1.00 GB available.", harness.ViewModel.RunToolTipText);
        Assert.Empty(harness.Launcher.StartCalls);

        harness.Launcher.UsedRamGb = 0;
        await harness.ViewModel.RefreshRamAsync();

        Assert.False(harness.ViewModel.IsRunRamExceeded);
        Assert.True(harness.ViewModel.RunOrStopCommand.CanExecute(null));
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
        harness.ViewModel.ActiveDocument!.Text = "await nb.Server.HackAsync(); // edited";
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Success(7);

        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        Assert.Equal("await nb.Server.HackAsync(); // edited", harness.Game.ReadFile("scripts/init.cs"));
        Assert.Contains(("home", "scripts/init.cs", 1, ""), harness.Launcher.StartCalls);
        Assert.Equal("Stop Script", harness.ViewModel.RunStopText);
        Assert.Contains(harness.ViewModel.OutputLines, line => line.Contains("PID 7"));
    }

    [Fact]
    public async Task RunOrStop_WhenThreadsAndArgsConfigured_StartsWithThem()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Success(5);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        var document = harness.ViewModel.ActiveDocument!;
        document.RunThreads = 3;
        document.RunArgsText = "alpha  beta\tgamma";

        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        Assert.Contains(("home", "scripts/init.cs", 3, "alpha beta gamma"), harness.Launcher.StartCalls);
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
            [new NullByte.Core.Scripting.ScriptDiagnosticInfo(
                "CS1002", "; expected", NullByte.Core.Scripting.ScriptDiagnosticSeverity.Error,
                1, 5, "scripts/init.cs")]);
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
        var diagnostic = new NullByte.Core.Scripting.ScriptDiagnosticInfo(
            "CS1234", "broken", NullByte.Core.Scripting.ScriptDiagnosticSeverity.Error,
            2, 1, "scripts/init.cs");
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Failure(
            "compile failed", [diagnostic]);
        harness.Launcher.MeasureResult = NullByte.Core.Scripting.ScriptRamResult.Failure(
            "compile failed", [diagnostic]);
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
        var info = RunningInfo(11, "scripts/init.cs");
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);
        Assert.Equal("Stop Script", harness.ViewModel.RunStopText);

        harness.Launcher.RunningProcesses.RemoveAll(process => process.Pid == 11);
        harness.Launcher.RaiseFailed(
            new NullByte.Core.Scripting.ScriptProcessInfo(
                11, "scripts/init.cs", [], 1, "home", NullByte.Core.Scripting.ScriptProcessState.Failed, 1.6),
            new InvalidOperationException("boom"));

        Assert.False(harness.ViewModel.IsActiveScriptRunning);
        Assert.Equal("Run Script", harness.ViewModel.RunStopText);
        Assert.Contains(harness.ViewModel.OutputLines, line => line.Contains("boom"));
    }

    [Fact]
    public async Task FileChangedEvent_ForCleanOpenDocument_ReloadsNewContentWithoutPrompt()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        var openedModifiedAt = document.OpenedModifiedAt;
        await harness.ViewModel.ActivateAsync();

        // A genuine external write: the on-disk content actually diverged.
        harness.Game.AddFile("notes.txt", "changed externally");
        harness.Game.EmitFileChanged("notes.txt");
        for (var i = 0; i < 200 && document.Text != "changed externally"; i++)
            await Task.Yield();

        Assert.Equal("changed externally", document.Text);
        Assert.False(document.IsDirty);
        Assert.False(document.IsChangedExternally);
        Assert.Null(document.ChangedExternallyToolTip);
        Assert.NotEqual(openedModifiedAt, document.OpenedModifiedAt);
        Assert.Equal(0, harness.Dialogs.ConfirmCount);
    }

    [Fact]
    public async Task FileChangedEvent_ForDirtyDocumentAndOverwriteAccepted_ReloadsNewContent()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        var openedModifiedAt = document.OpenedModifiedAt;
        document.Text = "unsaved edits";
        harness.Dialogs.ConfirmResult = true;

        harness.Game.AddFile("notes.txt", "changed externally");
        harness.Game.EmitFileChanged("notes.txt");
        for (var i = 0; i < 200 && document.Text != "changed externally"; i++)
            await Task.Yield();

        Assert.Equal(1, harness.Dialogs.ConfirmCount);
        Assert.Equal("changed externally", document.Text);
        Assert.False(document.IsDirty);
        Assert.False(document.IsChangedExternally);
        Assert.NotEqual(openedModifiedAt, document.OpenedModifiedAt);
    }

    [Fact]
    public async Task FileChangedEvent_ForDirtyDocumentAndOverwriteDeclined_KeepsEditsAndWarning()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        var openedModifiedAt = document.OpenedModifiedAt;
        document.Text = "unsaved edits";
        harness.Dialogs.ConfirmResult = false;

        harness.Game.AddFile("notes.txt", "changed externally");
        harness.Game.EmitFileChanged("notes.txt");
        for (var i = 0; i < 200 && !document.IsChangedExternally; i++)
            await Task.Yield();

        Assert.Equal(1, harness.Dialogs.ConfirmCount);
        Assert.Equal("unsaved edits", document.Text);
        Assert.True(document.IsDirty);
        Assert.True(document.IsChangedExternally);
        Assert.NotNull(document.ChangedExternallyToolTip);
        Assert.Equal(openedModifiedAt, document.OpenedModifiedAt);
    }

    [Fact]
    public async Task FileChangedEvent_AfterOwnSave_DoesNotMarkTabChangedExternally()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        document.Text = "edited in the editor";
        await harness.ViewModel.SaveActiveCommand.ExecuteAsync(null);
        Assert.False(document.IsDirty);
        var listingsBefore = harness.Game.ListingQueries.Count;

        // The real runtime publishes this event for the editor's own save write.
        harness.Game.EmitFileChanged("notes.txt");
        for (var i = 0; i < 200 && harness.Game.ListingQueries.Count == listingsBefore; i++)
            await Task.Yield();

        Assert.False(document.IsChangedExternally);
        Assert.Null(document.ChangedExternallyToolTip);
    }

    [Fact]
    public async Task FileChangedEvent_RewritingIdenticalContent_DoesNotMarkTabChangedExternally()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        var openedModifiedAt = document.OpenedModifiedAt;

        harness.Game.AddFile("notes.txt", "plain notes");
        harness.Game.EmitFileChanged("notes.txt");
        for (var i = 0; i < 200 && document.OpenedModifiedAt == openedModifiedAt; i++)
            await Task.Yield();

        Assert.False(document.IsChangedExternally);
        // The identical on-disk snapshot's timestamp is adopted, so the next save passes.
        Assert.NotEqual(openedModifiedAt, document.OpenedModifiedAt);
    }

    [Fact]
    public async Task FileChangedEvent_DeletedFile_MarksTabChangedExternally()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        await harness.ViewModel.ActivateAsync();

        harness.Game.RemoveFile("notes.txt");
        harness.Game.EmitFileChanged("notes.txt", kind: "deleted");
        for (var i = 0; i < 200 && !document.IsChangedExternally; i++)
            await Task.Yield();

        Assert.True(document.IsChangedExternally);
    }

    [Fact]
    public async Task FileChangedEvent_ForOtherPath_DoesNotMarkOpenDocument()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/notes.txt"));
        var document = harness.ViewModel.ActiveDocument!;
        await harness.ViewModel.ActivateAsync();
        var listingsBefore = harness.Game.ListingQueries.Count;

        harness.Game.EmitFileChanged("scripts/init.cs");
        for (var i = 0; i < 200 && harness.Game.ListingQueries.Count == listingsBefore; i++)
            await Task.Yield();

        Assert.False(document.IsChangedExternally);
        // Explorer still refreshes for a current-server change.
        Assert.True(harness.Game.ListingQueries.Count > listingsBefore);
    }

    [Fact]
    public async Task GetCompletionsAsync_UsesOriginServerAndOpenBufferSnapshots()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Game.AddFile("scripts/util.cs", "public static class Util { }");
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        var activeDocument = harness.ViewModel.ActiveDocument!;
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/util.cs"));
        var includeDocument = harness.ViewModel.ActiveDocument!;
        includeDocument.Text = "public static class Util { public static string Name { get; } }";
        harness.ViewModel.ActiveDocument = activeDocument;

        activeDocument.Text = "#include \"scripts/util.cs\"\nawait nb.";
        var result = await harness.ViewModel.GetCompletionsAsync(
            activeDocument,
            activeDocument.Text.Length,
            ScriptCompletionTriggerKind.Insertion,
            '.',
            TestContext.Current.CancellationToken);

        Assert.Equal(activeDocument.LanguageDocumentId, result.DocumentId);
        Assert.Equal(activeDocument.TextVersion, result.DocumentVersion);
        Assert.Equal(activeDocument.LanguageDocumentId, harness.LanguageService.LastRequest!.DocumentId);
        Assert.Equal(ScriptCompletionTriggerKind.Insertion, harness.LanguageService.LastRequest.TriggerKind);
        Assert.Equal('.', harness.LanguageService.LastRequest.TriggerCharacter);
        Assert.Contains(
            harness.SourceSnapshots.LastOpenDocuments,
            file => file.Path == "scripts/util.cs" && file.SourceText == includeDocument.Text);
    }

    [Fact]
    public async Task RunOrStop_WhenStartedProcessAlreadyFinished_ShowsRunNotStop()
    {
        await using var harness = await CreateHarnessAsync();
        // Fast script: StartAsync reports success but the process is no longer
        // in the launcher's running list by the time the editor reconciles.
        harness.Launcher.SimulateImmediateCompletion = true;
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Success(21);
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));

        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);

        Assert.False(harness.ViewModel.IsActiveScriptRunning);
        Assert.Equal("Run Script", harness.ViewModel.RunStopText);
    }

    [Fact]
    public async Task ProcessKilled_WhenRunningProcessKilled_ClearsStopState()
    {
        await using var harness = await CreateHarnessAsync();
        harness.Launcher.StartResult = NullByte.Core.Scripting.ScriptStartResult.Success(23);
        var info = RunningInfo(23, "scripts/init.cs");
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await harness.ViewModel.RunOrStopCommand.ExecuteAsync(null);
        Assert.Equal("Stop Script", harness.ViewModel.RunStopText);

        harness.Launcher.RunningProcesses.RemoveAll(process => process.Pid == 23);
        harness.Launcher.RaiseKilled(info);

        Assert.False(harness.ViewModel.IsActiveScriptRunning);
        Assert.Equal("Run Script", harness.ViewModel.RunStopText);
    }

    [Fact]
    public async Task ScriptMemory_WhenSwitchingDocuments_DoesNotShowPreviousDocumentMeasurement()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await WaitForConditionAsync(() => harness.ViewModel.ScriptMemoryDisplay == "1.60 GB");
        var firstDocument = harness.ViewModel.ActiveDocument!;
        harness.Game.AddFile("scripts/other.cs", "var other = 1;");

        var pendingMeasurement = new TaskCompletionSource<NullByte.Core.Scripting.ScriptRamResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Launcher.MeasureBufferAsyncHandler = _ => pendingMeasurement.Task;
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/other.cs"));
        await WaitForConditionAsync(() => harness.Launcher.MeasureBufferCalls.Count == 2);

        var secondDocument = harness.ViewModel.ActiveDocument!;
        Assert.Equal("—", harness.ViewModel.ScriptMemoryDisplay);

        pendingMeasurement.SetResult(NullByte.Core.Scripting.ScriptRamResult.Success(2.4));
        await WaitForConditionAsync(() => harness.ViewModel.ScriptMemoryDisplay == "2.40 GB");

        Assert.Equal(1.6, firstDocument.RamMeasurement?.RamCostGb);
        Assert.Equal(2.4, secondDocument.RamMeasurement?.RamCostGb);
    }

    [Fact]
    public async Task RefreshRamAsync_WhenServerOnlyRefreshOccurs_DoesNotInvalidateScriptMeasurement()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await WaitForConditionAsync(() => harness.ViewModel.ScriptMemoryDisplay == "1.60 GB");

        var pendingMeasurement = new TaskCompletionSource<NullByte.Core.Scripting.ScriptRamResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Launcher.MeasureBufferAsyncHandler = _ => pendingMeasurement.Task;
        var measurementTask = harness.ViewModel.RefreshRamAsync();
        await WaitForConditionAsync(() => harness.Launcher.MeasureBufferCalls.Count == 2);

        await harness.ViewModel.RefreshRamAsync(measureScript: false);
        pendingMeasurement.SetResult(NullByte.Core.Scripting.ScriptRamResult.Success(2.4));
        await measurementTask;

        Assert.Equal("2.40 GB", harness.ViewModel.ScriptMemoryDisplay);
    }

    [Fact]
    public async Task SessionReplacement_WhenScriptDocumentRemainsOpen_DisablesRunAndBufferMeasurement()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await WaitForConditionAsync(() => harness.ViewModel.ScriptMemoryDisplay == "1.60 GB");
        var measurementCount = harness.Launcher.MeasureBufferCalls.Count;

        await harness.Session.ReplaceAsync(new FakeEditorGame());
        await WaitForConditionAsync(() =>
            harness.ViewModel.ScriptMemoryTooltip.Contains("previous game session", StringComparison.Ordinal));

        Assert.False(harness.ViewModel.RunOrStopCommand.CanExecute(null));
        Assert.Contains("Save this document into the current game", harness.ViewModel.RunToolTipText);
        Assert.Equal(measurementCount, harness.Launcher.MeasureBufferCalls.Count);
        Assert.Empty(harness.Launcher.StartCalls);
    }

    [Fact]
    public async Task TextChanged_WhenActiveScriptEdits_DebouncesBufferMeasurement()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await WaitForConditionAsync(() => harness.Launcher.MeasureBufferCalls.Count == 1);
        harness.Launcher.MeasureBufferCalls.Clear();
        harness.Launcher.MeasureCalls.Clear();

        var document = harness.ViewModel.ActiveDocument!;
        document.Text = "first edit";
        await Task.Delay(100, TestContext.Current.CancellationToken);
        document.Text = "second edit";

        await WaitForConditionAsync(() => harness.Launcher.MeasureBufferCalls.Count == 1);
        Assert.Equal("second edit", Assert.Single(harness.Launcher.MeasureBufferCalls).SourceText);
    }

    [Fact]
    public async Task RefreshRamAsync_WhenBufferChangesDuringMeasurement_IgnoresStaleResult()
    {
        await using var harness = await CreateHarnessAsync();
        Assert.True(await harness.ViewModel.OpenFileAsync("/scripts/init.cs"));
        await WaitForConditionAsync(() => harness.Launcher.MeasureBufferCalls.Count == 1);
        await WaitForConditionAsync(() => harness.ViewModel.ScriptMemoryDisplay == "1.60 GB");

        var staleMeasurement = new TaskCompletionSource<NullByte.Core.Scripting.ScriptRamResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        harness.Launcher.MeasureBufferAsyncHandler = source => source == "await nb.Server.HackAsync();"
            ? staleMeasurement.Task
            : Task.FromResult(NullByte.Core.Scripting.ScriptRamResult.Success(2.4));

        var refreshTask = harness.ViewModel.RefreshRamAsync();
        await WaitForConditionAsync(() => harness.Launcher.MeasureBufferCalls.Count == 2);
        harness.ViewModel.ActiveDocument!.Text = "new buffer";
        staleMeasurement.SetResult(NullByte.Core.Scripting.ScriptRamResult.Success(9.9));
        await refreshTask;

        Assert.Equal("—", harness.ViewModel.ScriptMemoryDisplay);
        await WaitForConditionAsync(() => harness.Launcher.MeasureBufferCalls.Any(call => call.SourceText == "new buffer"));
        await WaitForConditionAsync(() => harness.ViewModel.ScriptMemoryDisplay == "2.40 GB");
    }

    private static async Task WaitForConditionAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            timeout.Token, TestContext.Current.CancellationToken);
        while (!condition())
            await Task.Delay(10, cancellation.Token);
    }

    private sealed class TrackingDisposable : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class FakeSettingsStore : ISettingsStore
    {
        public AppSettings Load() => new() { ShowStartupAnimation = false, GameSpeedMultiplier = 1 };

        public void Save(AppSettings settings) { }
    }

    private static NullByte.Core.Scripting.ScriptProcessInfo RunningInfo(int pid, string filename) =>
        new(pid, filename, [], 1, "home", NullByte.Core.Scripting.ScriptProcessState.Running, 1.6);

    private static async Task<Harness> CreateHarnessAsync()
    {
        var game = new FakeEditorGame();
        var session = new GameSession(game);
        var dialogs = new FakeUserDialogService(true);
        var navigation = new FakeNavigationService();
        var terminalSession = new TerminalSession(new EditDispatch());
        var terminal = new TerminalViewModel(terminalSession);
        var launcher = new FakeScriptLauncher();
        var languageService = new FakeScriptLanguageService();
        var sourceSnapshots = new FakeScriptSourceSnapshotProvider();
        var viewModel = new EditorWorkspaceViewModel(
            dialogs, session, navigation, terminal, launcher, languageService, sourceSnapshots);
        await Task.CompletedTask;
        return new Harness(
            game, session, dialogs, navigation, terminalSession, launcher, languageService, sourceSnapshots, viewModel);
    }

    private sealed record Harness(
        FakeEditorGame Game,
        GameSession Session,
        FakeUserDialogService Dialogs,
        FakeNavigationService Navigation,
        TerminalSession TerminalSession,
        FakeScriptLauncher Launcher,
        FakeScriptLanguageService LanguageService,
        FakeScriptSourceSnapshotProvider SourceSnapshots,
        EditorWorkspaceViewModel ViewModel) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Session.DisposeAsync();
    }

    private sealed class FakeScriptLanguageService : IScriptLanguageService
    {
        public ScriptLanguageRequest? LastRequest { get; private set; }

        public Task<ScriptCompletionResult> GetCompletionsAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default)
        {
            LastRequest = request;
            return Task.FromResult(new ScriptCompletionResult(
                request.DocumentId, request.DocumentVersion, request.CaretOffset, []));
        }

        public Task<ScriptHoverResult?> GetHoverAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptHoverResult?>(null);

        public Task<ScriptSignatureHelp?> GetSignatureHelpAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptSignatureHelp?>(null);

        public Task<ScriptDefinitionResult?> GetDefinitionAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ScriptDefinitionResult?>(null);

        public Task<IReadOnlyList<ScriptDiagnosticInfo>> GetDiagnosticsAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ScriptDiagnosticInfo>>([]);

        public Task<ScriptRamCostResult> GetRamCostAsync(
            ScriptLanguageRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ScriptRamCostResult(null, [], []));
    }

    private sealed class FakeScriptSourceSnapshotProvider : IScriptSourceSnapshotProvider
    {
        public IReadOnlyList<ScriptSourceFile> LastOpenDocuments { get; private set; } = [];

        public Task<IReadOnlyList<ScriptSourceFile>> GetIncludedSourcesAsync(
            Guid originServerId,
            string fileName,
            string sourceText,
            IReadOnlyList<ScriptSourceFile> openDocuments,
            CancellationToken cancellationToken = default)
        {
            LastOpenDocuments = openDocuments;
            return Task.FromResult<IReadOnlyList<ScriptSourceFile>>([]);
        }
    }

    private sealed class EditDispatch : IRoutineDispatcher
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
