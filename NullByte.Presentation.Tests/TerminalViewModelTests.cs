using NullByte.Core.Terminal;
using NullByte.ViewModels.Workspace;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests;

public sealed class TerminalViewModelTests
{
    private sealed class TestDispatcher : ITerminalCommandDispatcher
    {
        public TerminalOperationProgress? ActiveOperation { get; private set; }

        public event Action<TerminalOperationProgress?>? OperationProgressChanged;

        public event Action<TerminalOutputEntry>? OutputProduced
        {
            add { }
            remove { }
        }

        public void SetOperation(TerminalOperationProgress? operation)
        {
            ActiveOperation = operation;
            OperationProgressChanged?.Invoke(operation);
        }

        public TerminalCommandResult Dispatch(string command) =>
            command.Trim().ToLowerInvariant() switch
            {
                "help" => TerminalCommandResult.Continue(
                    new TerminalOutputEntry("Available commands:", TerminalOutputKind.Narrative)),
                "clear" => TerminalCommandResult.Clear(),
                _ => TerminalCommandResult.Continue()
            };
    }

    [Fact]
    public void OperationStarted_ProjectsProgressAndDisablesCommandSubmission()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));

        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.4));
        FlushDispatcher();

        Assert.True(viewModel.IsBusy);
        Assert.Equal("HACK  /  foodnstuff", viewModel.OperationDescription);
        Assert.Equal(40, viewModel.OperationProgressPercent);
        Assert.False(viewModel.SubmitCommandCommand.CanExecute(null));
        Assert.True(viewModel.CancelOperationCommand.CanExecute(null));
    }

    [Fact]
    public void OperationCompleted_RestoresCommandSubmission()
    {
        var dispatcher = new TestDispatcher();
        var viewModel = new TerminalViewModel(new TerminalSession(dispatcher));
        dispatcher.SetOperation(new TerminalOperationProgress("hack", "foodnstuff", 0.4));

        dispatcher.SetOperation(null);
        FlushDispatcher();

        Assert.False(viewModel.IsBusy);
        Assert.True(viewModel.SubmitCommandCommand.CanExecute(null));
    }

    [Fact]
    public void Construct_ApplicationSessionIsNew_ProjectsTranscriptIntoPresentationState()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        Assert.Equal("root@nullbyte:~$", viewModel.Prompt);
        Assert.Collection(
            viewModel.OutputLines,
            line => Assert.Equal(TerminalLineKind.Narrative, line.Kind),
            line => Assert.Equal(TerminalLineKind.System, line.Kind),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Contains("help", line.Text),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Equal(TerminalLineKind.Output, line.Kind));
    }

    [Fact]
    public void AppendOutput_NewSystemMessage_ReflectsItInPresentationState()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        session.AppendOutput(new TerminalOutputEntry("New system message", TerminalOutputKind.System));
        FlushDispatcher();

        Assert.Equal("New system message", viewModel.OutputLines[^1].Text);
        Assert.Equal(TerminalLineKind.System, viewModel.OutputLines[^1].Kind);
    }

    [Fact]
    public void SubmitCommand_HelpCommand_ClearsInputAndDisplaysHelp()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session)
        {
            CommandInput = "help"
        };

        viewModel.SubmitCommandCommand.Execute(null);
        FlushDispatcher();

        Assert.Equal(string.Empty, viewModel.CommandInput);
        Assert.Contains(viewModel.OutputLines, line => line.Text == "root@nullbyte:~$ help");
        Assert.Contains(viewModel.OutputLines, line => line.Text == "Available commands:");
    }

    [Fact]
    public void SubmitCommand_ClearCommand_ReflectsClearedTranscript()
    {
        var session = new TerminalSession(new TestDispatcher());
        var viewModel = new TerminalViewModel(session);

        session.SubmitCommand("clear");
        FlushDispatcher();

        Assert.Empty(viewModel.OutputLines);
    }

    private static void FlushDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(
            DispatcherPriority.ApplicationIdle,
            new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
}
