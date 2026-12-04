using NullByte.Core.Terminal;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class TerminalSessionTests
{
    [Fact]
    public void Construct_NewSession_StartsWithInitialTranscript()
    {
        var session = TerminalSessionFactory.Create();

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
    public void AppendOutput_NewEntry_NotifiesSubscribersAndUpdatesTranscript()
    {
        var session = TerminalSessionFactory.Create();
        TerminalOutputEntry? notifiedEntry = null;
        session.OutputAdded += entry => notifiedEntry = entry;
        var entryToAppend = new TerminalOutputEntry("Connected", TerminalOutputKind.System);

        session.AppendOutput(entryToAppend);

        Assert.Same(entryToAppend, notifiedEntry);
        Assert.Same(entryToAppend, session.Output[^1]);
    }

    [Fact]
    public void SubmitCommand_HelpCommand_AppendsCommandAndHelpOutput()
    {
        var session = TerminalSessionFactory.Create();

        session.SubmitCommand("help");

        Assert.Equal("root@nullbyte:~$ help", session.Output[^4].Text);
        Assert.Equal(TerminalOutputKind.Command, session.Output[^4].Kind);
        Assert.Equal("Available commands:", session.Output[^3].Text);
        Assert.Contains("help", session.Output[^2].Text);
        Assert.Contains("clear", session.Output[^1].Text);
    }

    [Fact]
    public void SubmitCommand_ClearCommand_ClearsTranscriptAndNotifiesSubscribers()
    {
        var session = TerminalSessionFactory.Create();
        var wasCleared = false;
        session.OutputCleared += () => wasCleared = true;

        session.SubmitCommand("clear");

        Assert.Empty(session.Output);
        Assert.True(wasCleared);
    }

    [Fact]
    public void SubmitCommand_UnknownCommand_ReturnsHelpfulFeedback()
    {
        var session = TerminalSessionFactory.Create();

        session.SubmitCommand("nonsense");

        Assert.Equal("root@nullbyte:~$ nonsense", session.Output[^3].Text);
        Assert.Contains("Unknown command", session.Output[^2].Text);
        Assert.Contains("help", session.Output[^1].Text);
    }

    [Fact]
    public void SubmitCommand_BlankCommand_DoesNotChangeTranscript()
    {
        var session = TerminalSessionFactory.Create();
        var initialOutputCount = session.Output.Count;

        session.SubmitCommand("   ");

        Assert.Equal(initialOutputCount, session.Output.Count);
    }
}
