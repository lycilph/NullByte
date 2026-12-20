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
        using var viewModel = new TerminalViewModel(terminal, new ImmediateDispatcher());
        viewModel.Input = "status";

        await viewModel.SubmitCommand.ExecuteAsync(null);

        Assert.Equal(string.Empty, viewModel.Input);
        Assert.Equal(
            ["NullByte terminal ready. Type 'help' for commands.", "> status", "result"],
            viewModel.Lines.Select(line => line.Text));
        Assert.Equal(
            [TerminalEntryKind.System, TerminalEntryKind.Input, TerminalEntryKind.Output],
            viewModel.Lines.Select(line => line.Kind));
        Assert.Equal(["status"], terminal.ExecutedInputs);
    }

    [Fact]
    public async Task SubmitAsync_WithWhitespace_DoesNotExecuteOrAppend()
    {
        var terminal = new FakeTerminal();
        using var viewModel = new TerminalViewModel(terminal, new ImmediateDispatcher())
        {
            Input = "   "
        };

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
        using var viewModel = new TerminalViewModel(terminal, new ImmediateDispatcher())
        {
            Input = "explode"
        };

        await viewModel.SubmitCommand.ExecuteAsync(null);

        var entry = Assert.Single(viewModel.Lines, line => line.Kind == TerminalEntryKind.Error);
        Assert.Equal("boom", entry.Text);
    }

    [Fact]
    public void PublishNotification_WhenReceived_AppendsLine()
    {
        var terminal = new FakeTerminal();
        using var viewModel = new TerminalViewModel(terminal, new ImmediateDispatcher());

        terminal.PublishNotification(new TerminalEntry("Hacking level increased to 2.", TerminalEntryKind.System));

        var entry = Assert.Single(
            viewModel.Lines,
            line => line.Text == "Hacking level increased to 2." && line.Kind == TerminalEntryKind.System);
        Assert.NotNull(entry);
    }
}
