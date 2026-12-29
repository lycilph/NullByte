using NullByte.Core.Runtime;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class TerminalViewModelTests
{
    [Fact]
    public async Task Prompt_WhenLocationAccessAndSessionChange_UpdatesAndEchoesSubmissionSnapshot()
    {
        var first = new FakeGame();
        var terminal = new FakeTerminal();
        using var session = new GameSession(first);
        using var viewModel = new TerminalViewModel(
            session, terminal, new ImmediateDispatcher(), new TerminalCommandCatalog([]),
            new TerminalCompletionContext(session));

        Assert.Equal("guest@home $ ", viewModel.Prompt);
        first.Publish(FakeGame.CreateView(first.Current.Player with
        {
            CurrentServer = "remote",
            CurrentDirectory = "scripts"
        }));
        Assert.Equal("guest@remote:/scripts $ ", viewModel.Prompt);
        first.Publish(FakeGame.CreateView(first.Current.Player with { HasRootAccess = true }));
        Assert.Equal("root@remote:/scripts $ ", viewModel.Prompt);

        terminal.ExecuteHandler = (_, _) =>
        {
            first.Publish(FakeGame.CreateView(first.Current.Player with
            {
                CurrentServer = "home",
                CurrentDirectory = string.Empty
            }));
            return Task.FromResult<IReadOnlyList<TerminalEntry>>([]);
        };
        viewModel.Input = "home";
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.Equal("root@remote:/scripts $ home", viewModel.Lines.Last().Text);
        Assert.Equal("root@home $ ", viewModel.Prompt);

        var second = new FakeGame();
        session.Replace(second);
        Assert.Equal("guest@home $ ", viewModel.Prompt);
        first.Publish(FakeGame.CreateView(first.Current.Player with { CurrentServer = "stale" }));
        Assert.Equal("guest@home $ ", viewModel.Prompt);
    }

    [Fact]
    public async Task SubmitAsync_WithInput_AppendsInputAndEntriesAndClearsInput()
    {
        var terminal = new FakeTerminal
        {
            ExecuteHandler = (_, _) => Task.FromResult<IReadOnlyList<TerminalEntry>>(
                [new TerminalEntry("result")])
        };
        using var viewModel = CreateViewModel(terminal);
        viewModel.Input = "status";

        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, viewModel.Input);
        Assert.True(viewModel.IsInputEnabled);
        Assert.Equal(
            ["NullByte terminal ready. Type 'help' for commands.", "guest@home $ status", "result"],
            viewModel.Lines.Select(line => line.Text));
        Assert.Equal(
            [TerminalEntryKind.System, TerminalEntryKind.Input, TerminalEntryKind.Output],
            viewModel.Lines.Select(line => line.Kind));
        Assert.Equal(["status"], terminal.ExecutedInputs);
    }

    [Fact]
    public async Task SubmitAsync_WhileExecuting_DisablesInputUntilExecutionCompletes()
    {
        var execution = new TaskCompletionSource<IReadOnlyList<TerminalEntry>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var terminal = new FakeTerminal
        {
            ExecuteHandler = (_, _) => execution.Task
        };
        using var viewModel = CreateViewModel(terminal);
        viewModel.Input = "status";

        var submitTask = viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.False(viewModel.IsInputEnabled);
        Assert.True(viewModel.IsSubmitting);

        execution.SetResult([]);
        await submitTask;

        Assert.True(viewModel.IsInputEnabled);
        Assert.False(viewModel.IsSubmitting);
    }

    [Fact]
    public async Task SubmitAsync_WithWhitespace_DoesNotExecuteOrAppend()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);
        viewModel.Input = "   ";

        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.Empty(terminal.ExecutedInputs);
        Assert.Single(viewModel.Lines);
    }

    [Fact]
    public async Task SubmitAsync_WhenTerminalThrows_AppendsErrorMessage()
    {
        var terminal = new FakeTerminal
        {
            ExecuteHandler = (_, _) => Task.FromException<IReadOnlyList<TerminalEntry>>(
                new InvalidOperationException("boom"))
        };
        using var viewModel = CreateViewModel(terminal);
        viewModel.Input = "explode";

        await viewModel.SubmitCommand.ExecuteAsync(null);

        var entry = Assert.Single(viewModel.Lines, line => line.Kind == TerminalEntryKind.Error);
        Assert.Equal("boom", entry.Text);
        Assert.True(viewModel.IsInputEnabled);
    }

    [Fact]
    public void PublishNotification_WhenReceived_AppendsLine()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);

        terminal.PublishNotification(new TerminalEntry("Hacking level increased to 2.", TerminalEntryKind.System));

        var entry = Assert.Single(
            viewModel.Lines,
            line => line.Text == "Hacking level increased to 2." && line.Kind == TerminalEntryKind.System);
        Assert.NotNull(entry);
    }

    [Fact]
    public async Task MoveHistory_AfterSubmittingCommands_CyclesWithoutWrappingAndReturnsToEmptyDraft()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);
        await SubmitAsync(viewModel, "status");
        await SubmitAsync(viewModel, "scan");

        viewModel.MoveHistory(-1);
        Assert.Equal("scan", viewModel.Input);
        viewModel.MoveHistory(-1);
        Assert.Equal("status", viewModel.Input);
        viewModel.MoveHistory(-1);
        Assert.Equal("status", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal("scan", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal(string.Empty, viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal(string.Empty, viewModel.Input);
    }

    [Fact]
    public async Task MoveHistory_WithDraftTypedBeforeRecall_DownBeyondNewestRestoresDraft()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);
        await SubmitAsync(viewModel, "status");
        await SubmitAsync(viewModel, "scan");
        viewModel.Input = "draft";

        viewModel.MoveHistory(-1);
        Assert.Equal("scan", viewModel.Input);
        viewModel.Input = "edited";
        viewModel.MoveHistory(-1);
        Assert.Equal("status", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal("scan", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal("draft", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal("draft", viewModel.Input);

        viewModel.MoveHistory(-1);
        Assert.Equal("scan", viewModel.Input);
    }

    [Fact]
    public async Task SubmitAsync_WithCommands_RecordsHistoryAndSkipsOnlyConsecutiveDuplicates()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);
        await SubmitAsync(viewModel, "status");
        await SubmitAsync(viewModel, "status");
        await SubmitAsync(viewModel, "scan");
        await SubmitAsync(viewModel, "status");

        Assert.Equal(["status", "scan", "status"], terminal.History.Entries);
    }

    [Fact]
    public async Task SubmitAsync_WhenTerminalThrows_StillRecordsCommandForHistory()
    {
        var terminal = new FakeTerminal
        {
            ExecuteHandler = (_, _) => Task.FromException<IReadOnlyList<TerminalEntry>>(
                new InvalidOperationException("boom"))
        };
        using var viewModel = CreateViewModel(terminal);
        await SubmitAsync(viewModel, "explode");

        viewModel.MoveHistory(-1);

        Assert.Equal("explode", viewModel.Input);
    }

    [Fact]
    public async Task SubmitAsync_WithWhitespace_DoesNotRecordHistory()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);
        await SubmitAsync(viewModel, "   ");

        Assert.Empty(terminal.History.Entries);
    }

    [Fact]
    public void MoveHistory_WithNoHistory_LeavesCurrentInputUnchanged()
    {
        using var viewModel = CreateViewModel(new FakeTerminal());
        viewModel.Input = "draft";

        viewModel.MoveHistory(-1);
        Assert.Equal("draft", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal("draft", viewModel.Input);
    }

    [Fact]
    public async Task MoveHistory_AfterEditingRecalledCommand_ContinuesFromBrowsedPosition()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);
        await SubmitAsync(viewModel, "status");
        await SubmitAsync(viewModel, "scan");
        await SubmitAsync(viewModel, "pwd");

        viewModel.MoveHistory(-1);
        viewModel.MoveHistory(-1);
        Assert.Equal("scan", viewModel.Input);

        viewModel.Input = "edited";

        viewModel.MoveHistory(-1);
        Assert.Equal("status", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal("scan", viewModel.Input);
    }

    [Fact]
    public async Task ClearInput_AfterBrowsingHistory_ClearsInputAndRestartsFromNewest()
    {
        var terminal = new FakeTerminal();
        using var viewModel = CreateViewModel(terminal);
        await SubmitAsync(viewModel, "status");
        await SubmitAsync(viewModel, "scan");
        viewModel.Input = "draft";
        viewModel.MoveHistory(-1);
        viewModel.MoveHistory(-1);

        viewModel.ClearInput();

        Assert.Equal(string.Empty, viewModel.Input);
        viewModel.MoveHistory(-1);
        Assert.Equal("scan", viewModel.Input);
        viewModel.MoveHistory(1);
        Assert.Equal(string.Empty, viewModel.Input);
    }

    [Fact]
    public async Task IsBlocked_WhenSet_DisablesInputCompletionAndSubmissionAndPreservesDraft()
    {
        var terminal = new FakeTerminal();
        var catalog = new TerminalCommandCatalog(
        [
            new TerminalCommandDescriptor("study", "study", () => true, (_, _) => Task.FromResult<IReadOnlyList<TerminalEntry>>([])),
            new TerminalCommandDescriptor("scan", "scan", () => true, (_, _) => Task.FromResult<IReadOnlyList<TerminalEntry>>([]))
        ]);
        using var viewModel = new TerminalViewModel(
            new FakeGame(),
            terminal,
            new ImmediateDispatcher(),
            catalog,
            new TerminalCompletionContext(new FakeGame()));
        terminal.History.Record("status");
        terminal.History.Record("scan");
        viewModel.Input = string.Empty;
        Assert.True(await viewModel.CompleteAsync());
        Assert.True(viewModel.IsCompletionOpen);
        viewModel.Input = "draft";

        viewModel.IsBlocked = true;

        Assert.False(viewModel.IsInputEnabled);
        Assert.False(viewModel.IsCompletionOpen);
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.Empty(terminal.ExecutedInputs);
        Assert.Equal("draft", viewModel.Input);
        viewModel.MoveHistory(-1);
        viewModel.ClearInput();
        viewModel.AcceptHighlightedCompletion();
        viewModel.AcceptCompletion("study");
        Assert.False(await viewModel.CompleteAsync());
        Assert.Equal("draft", viewModel.Input);

        viewModel.IsBlocked = false;

        Assert.True(viewModel.IsInputEnabled);
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.Equal(["draft"], terminal.ExecutedInputs);
    }

    private static async Task SubmitAsync(TerminalViewModel viewModel, string input)
    {
        viewModel.Input = input;
        await viewModel.SubmitCommand.ExecuteAsync(null);
    }

    private static TerminalViewModel CreateViewModel(ITerminal terminal) =>
        new(
            new FakeGame(),
            terminal,
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(new FakeGame()));
}
