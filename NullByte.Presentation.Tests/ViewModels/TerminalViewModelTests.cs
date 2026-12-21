using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;

namespace NullByte.Presentation.Tests.ViewModels;

public sealed class TerminalViewModelTests
{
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
            ["NullByte terminal ready. Type 'help' for commands.", "> status", "result"],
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

    private static TerminalViewModel CreateViewModel(ITerminal terminal) =>
        new(
            terminal,
            new ImmediateDispatcher(),
            new TerminalCommandCatalog([]),
            new TerminalCompletionContext(new FakeGame()));
}
