using NullByte.Application.Terminal;
using NullByte.ViewModels;

namespace NullByte.Tests;

public sealed class MainTerminalViewModelTests
{
    [Fact]
    public void Projects_application_session_into_presentation_state()
    {
        var session = new TerminalSession();
        var viewModel = new MainTerminalViewModel(session);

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
    public void Reflects_output_added_to_application_session()
    {
        var session = new TerminalSession();
        var viewModel = new MainTerminalViewModel(session);

        session.AppendOutput(new TerminalOutputEntry("New system message", TerminalOutputKind.System));

        Assert.Equal("New system message", viewModel.OutputLines[^1].Text);
        Assert.Equal(TerminalLineKind.System, viewModel.OutputLines[^1].Kind);
    }
}
