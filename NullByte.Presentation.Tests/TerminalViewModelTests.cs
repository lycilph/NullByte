using NullByte.Core.Terminal;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class TerminalViewModelTests
{
    [Fact]
    public void Construct_ApplicationSessionIsNew_ProjectsTranscriptIntoPresentationState()
    {
        var session = new TerminalSession(new TerminalCommandDispatcher());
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
        var session = new TerminalSession(new TerminalCommandDispatcher());
        var viewModel = new TerminalViewModel(session);

        session.AppendOutput(new TerminalOutputEntry("New system message", TerminalOutputKind.System));

        Assert.Equal("New system message", viewModel.OutputLines[^1].Text);
        Assert.Equal(TerminalLineKind.System, viewModel.OutputLines[^1].Kind);
    }

    [Fact]
    public void SubmitCommand_HelpCommand_ClearsInputAndDisplaysHelp()
    {
        var session = new TerminalSession(new TerminalCommandDispatcher());
        var viewModel = new TerminalViewModel(session)
        {
            CommandInput = "help"
        };

        viewModel.SubmitCommandCommand.Execute(null);

        Assert.Equal(string.Empty, viewModel.CommandInput);
        Assert.Contains(viewModel.OutputLines, line => line.Text == "root@nullbyte:~$ help");
        Assert.Contains(viewModel.OutputLines, line => line.Text == "Available commands:");
    }

    [Fact]
    public void SubmitCommand_ClearCommand_ReflectsClearedTranscript()
    {
        var session = new TerminalSession(new TerminalCommandDispatcher());
        var viewModel = new TerminalViewModel(session);

        session.SubmitCommand("clear");

        Assert.Empty(viewModel.OutputLines);
    }
}
