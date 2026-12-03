using NullByte.Application.Terminal;

namespace NullByte.Tests;

public sealed class TerminalSessionTests
{
    [Fact]
    public void Starts_with_initial_terminal_transcript()
    {
        var session = new TerminalSession();

        Assert.Equal("root@nullbyte:~$", session.Prompt);
        Assert.Collection(
            session.Output,
            line => Assert.Equal(TerminalOutputKind.Narrative, line.Kind),
            line => Assert.Equal(TerminalOutputKind.System, line.Kind),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Contains("help", line.Text),
            line => Assert.Equal(string.Empty, line.Text),
            line => Assert.Equal(TerminalOutputKind.Output, line.Kind));
    }

    [Fact]
    public void Appending_output_updates_transcript_and_notifies_subscribers()
    {
        var session = new TerminalSession();
        TerminalOutputEntry? notifiedEntry = null;
        session.OutputAdded += entry => notifiedEntry = entry;
        var entryToAppend = new TerminalOutputEntry("Connected", TerminalOutputKind.System);

        session.AppendOutput(entryToAppend);

        Assert.Same(entryToAppend, notifiedEntry);
        Assert.Same(entryToAppend, session.Output[^1]);
    }
}
