#pragma warning disable xUnit1051
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Scripting;
using NullByte.Scripting.Compilation;
using NullByte.Scripting.Language;
using System.Collections.Immutable;


using NullByte.Presentation.Interfaces.Enhanced.Editor;

namespace NullByte.Presentation.Tests.Editor;

public sealed class EditorWorkspaceViewModelTests
{
    [Fact]
    public async Task OpenFileAsync_ValidQuery_OpensTabWithoutReadCommand()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/hello.cs", "nb.Print(\"hi\");");
        await host.Workspace.ActivateAsync();

        var document = await host.Workspace.OpenFileAsync("scripts/hello.cs", relativeToWorkingDirectory: false);

        Assert.NotNull(document);
        Assert.Same(document, host.Workspace.ActiveDocument);
        Assert.Equal("home:hello.cs", document.TabTitle);
        Assert.True(document.IsScript);
        Assert.Equal("nb.Print(\"hi\");", document.Text);
        Assert.DoesNotContain(host.Game.SentCommands, item => item.Command is ReadFileCommand);
    }

    [Fact]
    public async Task SaveAsync_GuardedCurrentRevision_WritesAsUiAndClearsDirty()
    {
        using var host = new EditorTestHost();
        host.AddFile("notes.txt", "old");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("notes.txt", relativeToWorkingDirectory: false))!;
        var originalRevision = document.Revision;
        document.Text = "new";

        await host.Workspace.SaveAsync();

        var save = Assert.Single(host.Game.SentCommands, item => item.Command is SaveServerFileCommand);
        Assert.Equal(ActorKind.Ui, save.Actor.Kind);
        var command = Assert.IsType<SaveServerFileCommand>(save.Command);
        Assert.Equal(originalRevision, command.ExpectedRevision);
        Assert.Equal("new", command.Content);
        Assert.False(document.IsDirty);
        Assert.True(document.Revision.Value > originalRevision.Value);
        Assert.Equal("new", host.Files[(EditorTestHost.HomeId, "notes.txt")].Content);
    }

    [Fact]
    public async Task SaveAsync_StaleRevision_KeepsBufferDirtyAndReportsRejection()
    {
        using var host = new EditorTestHost();
        host.AddFile("notes.txt", "old");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("notes.txt", relativeToWorkingDirectory: false))!;
        document.Text = "mine";
        host.Files[(EditorTestHost.HomeId, "notes.txt")] = ("external", new FileRevision(999), DateTimeOffset.UtcNow);

        await host.Workspace.SaveAsync();

        Assert.True(document.IsDirty);
        Assert.Equal("mine", document.Text);
        Assert.True(document.StatusIsError);
        Assert.Contains("changed", document.Status, StringComparison.OrdinalIgnoreCase);
        Assert.Equal("external", host.Files[(EditorTestHost.HomeId, "notes.txt")].Content);
    }

    [Fact]
    public async Task ConfirmSaveAsAsync_RelativePath_CreatesParentsAndAdoptsIdentity()
    {
        using var host = new EditorTestHost();
        await host.Workspace.ActivateAsync();
        host.CurrentDirectory = "scripts";
        host.Game.Publish(host.CreateView(currentDirectory: "scripts"));
        var document = host.Workspace.NewDocument();
        document.Text = "await nb.Print(\"x\");";
        host.Workspace.BeginSaveAs(document);
        host.Workspace.SaveAsPath = "new/made.cs";

        await host.Workspace.ConfirmSaveAsAsync();

        var command = Assert.IsType<SaveServerFileCommand>(
            host.Game.SentCommands.Last(item => item.Command is SaveServerFileCommand).Command);
        Assert.Equal("scripts/new/made.cs", command.Path);
        Assert.True(command.CreateParents);
        Assert.Null(command.ExpectedRevision);
        Assert.Equal("scripts/new/made.cs", document.Path);
        Assert.False(document.IsUntitled);
        Assert.True(document.IsScript);
        Assert.False(document.IsDirty);
        Assert.False(host.Workspace.IsSaveAsOpen);
        Assert.True(host.Files.ContainsKey((EditorTestHost.HomeId, "scripts/new/made.cs")));
    }

    [Fact]
    public async Task ExternalModification_CleanReloadsAndDirtyKeepsBuffer()
    {
        using var host = new EditorTestHost();
        host.AddFile("notes.txt", "one");
        host.AddFile("draft.txt", "base");
        await host.Workspace.ActivateAsync();
        var clean = (await host.Workspace.OpenFileAsync("notes.txt", false, false))!;
        var dirty = (await host.Workspace.OpenFileAsync("draft.txt", false, false))!;
        dirty.Text = "my edits";

        host.Files[(EditorTestHost.HomeId, "notes.txt")] = ("two", new FileRevision(500), DateTimeOffset.UtcNow);
        host.Game.Emit(new FileModified("home", "notes.txt"));
        host.Files[(EditorTestHost.HomeId, "draft.txt")] = ("external", new FileRevision(501), DateTimeOffset.UtcNow);
        host.Game.Emit(new FileModified("home", "draft.txt"));

        Assert.Equal("two", clean.Text);
        Assert.False(clean.IsDirty);
        Assert.Equal("my edits", dirty.Text);
        Assert.True(dirty.IsDirty);
        Assert.True(dirty.IsExternalChanged);
    }

    [Fact]
    public async Task RuntimeReplacement_ClosesCleanAndDetachesDirtyDocuments()
    {
        using var host = new EditorTestHost(useSession: true);
        host.AddFile("clean.txt", "clean");
        host.AddFile("dirty.txt", "dirty");
        await host.Workspace.ActivateAsync();
        var clean = (await host.Workspace.OpenFileAsync("clean.txt", false, false))!;
        var dirty = (await host.Workspace.OpenFileAsync("dirty.txt", false, false))!;
        dirty.Text = "unsaved";
        await host.Workspace.ActivateAsync();

        var replacement = new FakeGame();
        replacement.Publish(host.CreateView());
        host.Session!.Replace(replacement);

        Assert.DoesNotContain(clean, host.Workspace.Documents);
        Assert.Contains(dirty, host.Workspace.Documents);
        Assert.True(dirty.IsDetached);
        Assert.True(dirty.IsDirty);
        Assert.True(host.Workspace.HasDirtyDocuments);
    }

    [Fact]
    public async Task Measurement_UsesUnsavedBufferAndShowsPerDocumentProblems()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/hello.cs", "ok");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("scripts/hello.cs", false, false))!;
        host.Scripts.MeasureHandler = (_, _, source) => source.Contains("bad", StringComparison.Ordinal)
            ? ScriptRamResult.Failure(
                "Compilation failed.",
                [new ScriptDiagnostic("NB0001", "broken", ScriptDiagnosticSeverity.Error, 1, 1, "scripts/hello.cs", 1, 3)])
            : ScriptRamResult.Success(2.2, breakdown: [new ScriptRamComponent("Base", 1.6)]);
        document.Text = "bad";

        await host.Workspace.MeasureActiveAsync();

        Assert.Contains(host.Scripts.Measurements, item => item.Source == "bad");
        Assert.Single(document.Diagnostics);
        Assert.Equal("broken", document.Diagnostics[0].Message);
        Assert.Equal("—", document.ScriptMemoryDisplay);
        Assert.False(document.IsMeasuring);
        Assert.Equal("Problems 1", host.Workspace.ProblemsTitle);

        document.Text = "good";
        await host.Workspace.MeasureActiveAsync();

        Assert.Empty(document.Diagnostics);
        Assert.Equal("2.20 GB", document.ScriptMemoryDisplay);

        document.RunThreadsText = "3";

        Assert.Equal("6.60 GB", document.ScriptMemoryDisplay);
        Assert.Contains("Per thread: 2.20 GB", document.ScriptMemoryTooltip);
        Assert.Contains("\u00D7 3 thread(s) = 6.60 GB", document.ScriptMemoryTooltip);
        Assert.Contains("Base", document.ScriptMemoryTooltip);

        document.RunThreadsText = "2";

        Assert.Equal("4.40 GB", document.ScriptMemoryDisplay);
    }

    [Fact]
    public async Task Measurement_Pending_ShowsCalculatingUntilResultArrives()
    {
        using var dispatcher = new OwnerThreadDispatcher();
        using var host = new EditorTestHost(
            dispatcher: dispatcher,
            measurementPendingDelay: TimeSpan.Zero);
        host.AddFile("scripts/hello.cs", "nb.Print(1);");
        await host.Workspace.ActivateAsync();
        var gate = new TaskCompletionSource<ScriptRamResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Scripts.AsyncMeasureHandler = (_, _, _, _) => gate.Task;

        var document = (await host.Workspace.OpenFileAsync("scripts/hello.cs", false, false))!;

        Assert.True(document.IsMeasuring);
        Assert.Equal("Calculating\u2026", document.ScriptMemoryDisplay);
        Assert.Contains("Calculating script RAM", document.ScriptMemoryTooltip);

        gate.SetResult(ScriptRamResult.Success(2.2, breakdown: [new ScriptRamComponent("Base", 1.6)]));
        dispatcher.PumpUntil(
            () => !document.IsMeasuring && document.ScriptMemoryDisplay == "2.20 GB",
            TimeSpan.FromSeconds(5));

        Assert.False(document.IsMeasuring);
        Assert.Equal("2.20 GB", document.ScriptMemoryDisplay);
        Assert.Contains("Per thread: 2.20 GB", document.ScriptMemoryTooltip);
    }

    [Fact]
    public async Task Measurement_PendingFailure_ClearsCalculatingState()
    {
        using var dispatcher = new OwnerThreadDispatcher();
        using var host = new EditorTestHost(
            dispatcher: dispatcher,
            measurementPendingDelay: TimeSpan.Zero);
        host.AddFile("scripts/hello.cs", "broken");
        await host.Workspace.ActivateAsync();
        var gate = new TaskCompletionSource<ScriptRamResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Scripts.AsyncMeasureHandler = (_, _, _, _) => gate.Task;

        var document = (await host.Workspace.OpenFileAsync("scripts/hello.cs", false, false))!;
        Assert.True(document.IsMeasuring);

        gate.SetResult(ScriptRamResult.Failure("Compilation failed."));
        dispatcher.PumpUntil(() => !document.IsMeasuring, TimeSpan.FromSeconds(5));

        Assert.False(document.IsMeasuring);
        Assert.Equal("—", document.ScriptMemoryDisplay);
        Assert.Equal("Compilation failed.", document.ScriptMemoryTooltip);
    }

    [Fact]
    public async Task Measurement_CompletedBeforePendingDelay_DoesNotShowCalculating()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/hello.cs", "nb.Print(1);");
        host.Scripts.MeasureHandler = (_, _, _) =>
            ScriptRamResult.Success(2.2, breakdown: [new ScriptRamComponent("Base", 1.6)]);
        await host.Workspace.ActivateAsync();

        var document = (await host.Workspace.OpenFileAsync("scripts/hello.cs", false, false))!;

        Assert.False(document.IsMeasuring);
        Assert.Equal("2.20 GB", document.ScriptMemoryDisplay);
    }

    [Fact]
    public async Task RunOrStopAsync_DirtyScript_SavesThenStartsWithArgumentsAndThreads()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/run.cs", "old");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("scripts/run.cs", false, false))!;
        document.Text = "new source";
        document.RunArgsText = "alpha beta";
        document.RunThreadsText = "3";

        await host.Workspace.RunOrStopAsync();

        Assert.Equal("new source", host.Files[(EditorTestHost.HomeId, "scripts/run.cs")].Content);
        Assert.False(document.IsDirty);
        var start = Assert.Single(host.Scripts.Starts);
        Assert.Equal("home", start.Hostname);
        Assert.Equal("scripts/run.cs", start.Path);
        Assert.Equal(["alpha", "beta"], start.Args);
        Assert.Equal(3, start.Threads);
        Assert.NotNull(document.RunningPid);

        var pid = document.RunningPid!.Value;
        host.Scripts.Terminate(new ScriptProcessInfo(
            pid,
            "scripts/run.cs",
            [],
            3,
            EditorTestHost.HomeId,
            "home",
            ScriptProcessState.Completed,
            8d,
            []));
        Assert.Null(document.RunningPid);
    }

    [Fact]
    public async Task CloseDocumentAsync_Dirty_RespectsConfirmation()
    {
        using var host = new EditorTestHost();
        await host.Workspace.ActivateAsync();
        var document = host.Workspace.NewDocument();
        document.Text = "unsaved";

        host.Dialogs.Results.Enqueue(false);
        await host.Workspace.CloseDocumentAsync(document);
        Assert.Contains(document, host.Workspace.Documents);

        host.Dialogs.Results.Enqueue(true);
        await host.Workspace.CloseDocumentAsync(document);
        Assert.DoesNotContain(document, host.Workspace.Documents);
        Assert.Equal(2, host.Dialogs.Calls);
    }

    [Fact]
    public async Task GetCompletionsAsync_UnsavedScript_RequestsUnsavedSourceAndIncludedFilesOnly()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/main.cs", "old");
        host.AddFile("scripts/leaf.cs", "leaf");
        host.AddFile("lib/shared.cs", "using System;");
        host.AddFile("lib/unused.cs", "unused");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("scripts/main.cs", false, false))!;
        const string source = "#include \"scripts/leaf.cs\"\n#include \"lib/shared.cs\"\nnb.";
        document.Text = source;
        var readPaths = new List<string>();
        host.ContentInterceptor = query =>
        {
            readPaths.Add(query.Path);
            return null;
        };
        host.Language.CompletionHandler = request => new ScriptCompletionResult(
            request.DocumentId,
            request.DocumentVersion,
            request.CaretOffset,
            [new ScriptCompletionItem("Print", "Method", "Print", [new ScriptTextChange(0, 0, "nb.")], 3)]);

        var result = await host.Workspace.GetCompletionsAsync(source.Length, '.');

        Assert.NotNull(result);
        Assert.Single(result.Items);
        var request = host.Language.LastRequest;
        Assert.NotNull(request);
        Assert.Equal(source, request.SourceText);
        Assert.Equal(source.Length, request.CaretOffset);
        Assert.Equal(document.Version, request.DocumentVersion);
        Assert.Contains(request.IncludedFiles, file => file.Path == "scripts/leaf.cs" && file.SourceText == "leaf");
        Assert.Contains(request.IncludedFiles, file => file.Path == "lib/shared.cs" && file.SourceText == "using System;");
        Assert.DoesNotContain(request.IncludedFiles, file => file.Path == "lib/unused.cs");
        Assert.DoesNotContain(request.IncludedFiles, file => file.Path == "scripts/main.cs");
        Assert.Equal(2, readPaths.Count);
        Assert.Contains("scripts/leaf.cs", readPaths);
        Assert.Contains("lib/shared.cs", readPaths);
        Assert.DoesNotContain("lib/unused.cs", readPaths);
        Assert.Equal(ScriptCompletionTriggerKind.Insertion, request.TriggerKind);
    }

    [Fact]
    public async Task GetCompletionsAsync_NoIncludes_DoesNotReadServerFiles()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/main.cs", "old");
        host.AddFile("lib/shared.cs", "using System;");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("scripts/main.cs", false, false))!;
        document.Text = "nb.";
        var readPaths = new List<string>();
        host.ContentInterceptor = query =>
        {
            readPaths.Add(query.Path);
            return null;
        };
        host.Language.CompletionHandler = request => new ScriptCompletionResult(
            request.DocumentId,
            request.DocumentVersion,
            request.CaretOffset,
            [new ScriptCompletionItem("Print", "Method", "Print", [new ScriptTextChange(0, 0, "nb.")], 3)]);

        var result = await host.Workspace.GetCompletionsAsync(3, '.');

        Assert.NotNull(result);
        var request = host.Language.LastRequest;
        Assert.NotNull(request);
        Assert.Empty(request.IncludedFiles);
        Assert.Empty(readPaths);
    }

    [Fact]
    public async Task GetCompletionsAsync_OpenIncludedBuffer_OverridesDiskContent()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/main.cs", "old");
        host.AddFile("lib/shared.cs", "disk content");
        await host.Workspace.ActivateAsync();
        var main = (await host.Workspace.OpenFileAsync("scripts/main.cs", false, false))!;
        var shared = (await host.Workspace.OpenFileAsync("lib/shared.cs", false, false))!;
        shared.Text = "unsaved buffer content";
        host.Workspace.ActivateDocument(main);
        main.Text = "#include \"lib/shared.cs\"\nnb.";
        var readPaths = new List<string>();
        host.ContentInterceptor = query =>
        {
            readPaths.Add(query.Path);
            return null;
        };
        host.Language.CompletionHandler = request => new ScriptCompletionResult(
            request.DocumentId,
            request.DocumentVersion,
            request.CaretOffset, []);

        await host.Workspace.GetCompletionsAsync(main.Text.Length, '.');

        var request = host.Language.LastRequest;
        Assert.NotNull(request);
        var included = Assert.Single(request.IncludedFiles, file => file.Path == "lib/shared.cs");
        Assert.Equal("unsaved buffer content", included.SourceText);
        Assert.DoesNotContain("lib/shared.cs", readPaths);
    }

    [Fact]
    public async Task SaveAsync_EditDuringPendingWrite_KeepsNewerEditDirty()
    {
        using var host = new EditorTestHost();
        host.AddFile("notes.txt", "base");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("notes.txt", false, false))!;
        document.Text = "first edit";
        var completion = new TaskCompletionSource<CommandResult<FileWriteResult>?>();
        host.AsyncSaveInterceptor = _ => completion.Task;

        var saveTask = host.Workspace.SaveAsync();
        document.Text = "newer edit";
        var revision = new FileRevision(700);
        host.Files[(EditorTestHost.HomeId, "notes.txt")] = ("first edit", revision, DateTimeOffset.UtcNow);
        completion.SetResult(CommandResult<FileWriteResult>.Success(
            new FileWriteResult(EditorTestHost.HomeId, "home", "notes.txt", revision, DateTimeOffset.UtcNow)));
        await saveTask;

        Assert.True(document.IsDirty);
        Assert.Equal("newer edit", document.Text);
        Assert.Equal("first edit", document.SavedText);
        Assert.Equal("first edit", host.Files[(EditorTestHost.HomeId, "notes.txt")].Content);
    }

    [Fact]
    public async Task OpenAndConfirmSaveAs_IdentityAlreadyOpen_IsRejected()
    {
        using var host = new EditorTestHost();
        host.AddFile("one.txt", "one");
        host.AddFile("two.txt", "two");
        await host.Workspace.ActivateAsync();
        var first = (await host.Workspace.OpenFileAsync("one.txt", false, false))!;
        var second = (await host.Workspace.OpenFileAsync("two.txt", false, false))!;
        host.Workspace.ActivateDocument(second);
        host.Workspace.BeginSaveAs(second);
        host.Workspace.SaveAsPath = "one.txt";

        await host.Workspace.ConfirmSaveAsAsync();

        Assert.Equal("two.txt", second.Path);
        Assert.Same(first, host.Workspace.Documents[0]);
        Assert.Equal(2, host.Workspace.Documents.Count);
        Assert.True(host.Workspace.PageStatusIsError);
        Assert.Equal("one", host.Files[(EditorTestHost.HomeId, "one.txt")].Content);
    }

    [Fact]
    public async Task ExternalDeletion_MarksDocumentDeletedAndBlocksGuardedSave()
    {
        using var host = new EditorTestHost();
        host.AddFile("gone.txt", "content");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("gone.txt", false, false))!;
        document.Text = "edited";
        host.Files.Remove((EditorTestHost.HomeId, "gone.txt"));

        host.Game.Emit(new FileDeleted("home", "gone.txt", false));

        Assert.True(document.IsDeleted);
        Assert.True(document.IsDirty);
        Assert.False(host.Workspace.CanSaveActive);
    }

    [Fact]
    public async Task RunOrStopAsync_TrackedProcess_StopKillsLaunchedPid()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/run.cs", "nb.Print(\"x\");");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("scripts/run.cs", false, false))!;
        await host.Workspace.RunOrStopAsync();
        var pid = Assert.IsType<int>(document.RunningPid);

        await host.Workspace.RunOrStopAsync();

        Assert.Equal([pid], host.Scripts.Killed);
        Assert.Single(host.Scripts.Starts);
    }

    [Fact]
    public async Task PlainDocument_IsNeverMeasuredOrRun()
    {
        using var host = new EditorTestHost();
        host.AddFile("notes.txt", "plain text");
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("notes.txt", false, false))!;

        await host.Workspace.MeasureActiveAsync();
        await host.Workspace.RunOrStopAsync();

        Assert.Empty(host.Scripts.Measurements);
        Assert.Empty(host.Scripts.Starts);
        Assert.Equal("—", document.ScriptMemoryDisplay);
        Assert.False(document.IsMeasuring);
        Assert.False(host.Workspace.CanRunActive);
    }

    [Fact]
    public async Task Explorer_LazyExpansionAndFileEventRefresh_PreservesExpandedDirectory()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/hello.cs", "old");
        await host.Workspace.ActivateAsync();
        var root = host.Workspace.Explorer.Root;
        Assert.NotNull(root);
        var scripts = Assert.Single(root.Children);
        Assert.True(scripts.IsDirectory);
        var placeholder = Assert.Single(scripts.Children);
        Assert.True(placeholder.IsPlaceholder);
        scripts.IsExpanded = true;
        await scripts.EnsureLoadedAsync();
        Assert.DoesNotContain(scripts.Children, node => node.IsPlaceholder);
        Assert.Contains(scripts.Children, node => node.Path == "scripts/hello.cs");

        host.AddFile("scripts/new.cs", "new");
        host.Game.Emit(new FileCreated("home", "scripts/new.cs", false));

        var refreshedRoot = host.Workspace.Explorer.Root;
        var refreshedScripts = Assert.Single(refreshedRoot!.Children);
        Assert.True(refreshedScripts.IsExpanded);
        Assert.Contains(refreshedScripts.Children, node => node.Path == "scripts/new.cs");
    }

    [Fact]
    public async Task OpenExplorerNodeAsync_Directory_TogglesExpansionWithoutOpeningDocument()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/hello.cs", "content");
        await host.Workspace.ActivateAsync();
        var scripts = Assert.Single(host.Workspace.Explorer.Root!.Children);

        await host.Workspace.OpenExplorerNodeAsync(scripts);

        Assert.True(scripts.IsExpanded);
        await scripts.EnsureLoadedAsync();
        Assert.Contains(scripts.Children, node => node.Path == "scripts/hello.cs");
        Assert.Empty(host.Workspace.Documents);

        await host.Workspace.OpenExplorerNodeAsync(scripts);

        Assert.False(scripts.IsExpanded);
        Assert.Empty(host.Workspace.Documents);
    }

    [Fact]
    public async Task ActivateAsync_ReenterWithPlainDocument_MutatesBoundCollectionsOnDispatcherThread()
    {
        using var dispatcher = new OwnerThreadDispatcher();
        using var host = new EditorTestHost(dispatcher: dispatcher, forceAsyncQueries: true);
        var initial = host.Workspace.ActivateAsync();
        dispatcher.PumpUntil(() => initial.IsCompleted, TimeSpan.FromSeconds(5));
        await initial;
        host.AddFile("notes.txt", "plain text");

        var open = Task.Run(async () =>
            await host.Workspace.OpenFileAsync("notes.txt", createIfMissing: false, relativeToWorkingDirectory: false));
        dispatcher.PumpUntil(
            () => open.IsCompleted && host.Workspace.Documents.Count == 1 && host.Workspace.ActiveDocument is not null,
            TimeSpan.FromSeconds(5));
        var document = (await open)!;
        var changeThreads = new List<int>();
        document.Diagnostics.CollectionChanged += (_, _) => changeThreads.Add(Environment.CurrentManagedThreadId);

        var reenter = Task.Run(async () => await host.Workspace.ActivateAsync());
        dispatcher.PumpUntil(() => reenter.IsCompleted && changeThreads.Count > 0, TimeSpan.FromSeconds(5));
        await reenter;

        Assert.NotEmpty(changeThreads);
        Assert.All(changeThreads, threadId => Assert.Equal(dispatcher.OwnerThreadId, threadId));
    }

    [Fact]
    public async Task OpenFile_NotifiesHasActiveDocumentSoEditorSurfaceBecomesVisible()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/hello.cs", "content");
        await host.Workspace.ActivateAsync();
        var changed = new List<string?>();
        host.Workspace.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        var document = await host.Workspace.OpenFileAsync("scripts/hello.cs", false, false);

        Assert.NotNull(document);
        Assert.True(host.Workspace.HasActiveDocument);
        Assert.Contains(nameof(EditorWorkspaceViewModel.HasActiveDocument), changed);
        Assert.Contains(nameof(EditorWorkspaceViewModel.ActiveDocument), changed);
    }

    [Fact]
    public void ToggleBottomPanel_CollapsedStrip_TogglesBackToExpanded()
    {
        using var host = new EditorTestHost();
        var changed = new List<string?>();
        host.Workspace.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        host.Workspace.ToggleBottomPanelCommand.Execute(null);
        Assert.True(host.Workspace.IsBottomPanelCollapsed);
        Assert.False(host.Workspace.IsBottomPanelExpanded);

        host.Workspace.ToggleBottomPanelCommand.Execute(null);
        Assert.False(host.Workspace.IsBottomPanelCollapsed);
        Assert.True(host.Workspace.IsBottomPanelExpanded);
        Assert.Contains(nameof(EditorWorkspaceViewModel.IsBottomPanelExpanded), changed);
    }

    [Fact]
    public async Task RunOrStopAsync_RequiredRamExceedsAvailable_DisablesRunAndExplains()
    {
        using var host = new EditorTestHost();
        host.AddFile("scripts/ram.cs", "nb.Print(\"x\");");
        host.Scripts.MeasureHandler = (_, _, _) =>
            ScriptRamResult.Success(3.0, breakdown: [new ScriptRamComponent("Base", 1.6)]);
        await host.Workspace.ActivateAsync();
        var document = (await host.Workspace.OpenFileAsync("scripts/ram.cs", false, false))!;
        await host.Workspace.MeasureActiveAsync();

        Assert.Equal(3.0, document.RequiredRunRamGb);
        Assert.False(host.Workspace.IsRunRamExceeded);
        Assert.True(host.Workspace.CanRunActive);

        document.RunThreadsText = "2";

        Assert.Equal(6.0, document.RequiredRunRamGb);
        Assert.True(host.Workspace.IsRunRamExceeded);
        Assert.False(host.Workspace.CanRunActive);
        Assert.True(host.Workspace.CanEditRunSettings);
        Assert.Equal(
            "Not enough RAM on home: needs 6.00 GB, 5.50 GB available.",
            host.Workspace.RunToolTipText);

        await host.Workspace.RunOrStopAsync();
        Assert.Empty(host.Scripts.Starts);
        Assert.True(host.Workspace.PageStatusIsError);

        document.RunThreadsText = "1";

        Assert.False(host.Workspace.IsRunRamExceeded);
        Assert.True(host.Workspace.CanRunActive);
        Assert.Equal(string.Empty, host.Workspace.RunToolTipText);
    }

    [Fact]
    public async Task ActivateAsync_RamPillTooltip_ListsUsageProcessesAndAvailableRam()
    {
        using var host = new EditorTestHost();
        await host.Workspace.ActivateAsync();

        Assert.Contains("Used: 2.50 GB of 8.00 GB on home", host.Workspace.RamPillTooltip);
        Assert.Contains("No scripts running.", host.Workspace.RamPillTooltip);
        Assert.Contains("Available: 5.50 GB", host.Workspace.RamPillTooltip);

        host.Scripts.RunningProcesses.Add(new ScriptProcessInfo(
            42,
            "scripts/run.cs",
            [],
            2,
            EditorTestHost.HomeId,
            "home",
            ScriptProcessState.Running,
            3.2,
            []));
        await host.Workspace.ActivateAsync();

        Assert.Contains("scripts/run.cs (2 thread(s)) \u2014 3.20 GB", host.Workspace.RamPillTooltip);
        Assert.DoesNotContain("No scripts running.", host.Workspace.RamPillTooltip);
    }

    [Fact]
    public async Task ShowHelpCommand_Invoked_ShowsTwoColumnEditorShortcutsDialog()
    {
        using var host = new EditorTestHost();
        await host.Workspace.ActivateAsync();

        await host.Workspace.ShowHelpCommand.ExecuteAsync(null);

        var dialog = Assert.IsType<EditorShortcutsDialogViewModel>(host.Dialogs.LastDialog);
        Assert.Equal("Editor shortcuts", dialog.Title);
        Assert.Contains(dialog.Shortcuts, entry => entry.Keys == "Ctrl+S" && entry.Action == "Save");
        Assert.Contains(dialog.Shortcuts, entry => entry.Keys == "Ctrl+Space" && entry.Action == "Completion");
        Assert.Contains(dialog.Shortcuts, entry => entry.Keys == "F12" && entry.Action == "Go to definition");
        Assert.Contains(dialog.Notes, note => note.Text.Contains("Run saves the script first", StringComparison.Ordinal));
        Assert.Contains(dialog.Notes, note => note.Text.Contains("Workspace > Terminal", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ConfirmCloseForShutdownAsync_DirtyDocument_UsesDialog()
    {
        using var host = new EditorTestHost();
        await host.Workspace.ActivateAsync();
        var document = host.Workspace.NewDocument();
        document.Text = "x";
        host.Dialogs.Results.Enqueue(false);
        Assert.False(await host.Workspace.ConfirmCloseForShutdownAsync());
        host.Dialogs.Results.Enqueue(true);
        Assert.True(await host.Workspace.ConfirmCloseForShutdownAsync());
        Assert.Equal(2, host.Dialogs.Calls);
    }
}
