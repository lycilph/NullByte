using NullByte.Core.Terminal;

namespace NullByte.Tests;

public sealed class TerminalSessionTests
{
    [Fact]
    public void Starts_with_initial_terminal_transcript()
    {
        var session = CreateSession();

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
        var session = CreateSession();
        TerminalOutputEntry? notifiedEntry = null;
        session.OutputAdded += entry => notifiedEntry = entry;
        var entryToAppend = new TerminalOutputEntry("Connected", TerminalOutputKind.System);

        session.AppendOutput(entryToAppend);

        Assert.Same(entryToAppend, notifiedEntry);
        Assert.Same(entryToAppend, session.Output[^1]);
    }

    [Fact]
    public void Submitting_help_appends_command_and_help_output()
    {
        var session = CreateSession();

        session.SubmitCommand("help");

        Assert.Equal("root@nullbyte:~$ help", session.Output[^4].Text);
        Assert.Equal(TerminalOutputKind.Command, session.Output[^4].Kind);
        Assert.Equal("Available commands:", session.Output[^3].Text);
        Assert.Contains("help", session.Output[^2].Text);
        Assert.Contains("clear", session.Output[^1].Text);
    }

    [Fact]
    public void Submitting_clear_clears_transcript_and_notifies_subscribers()
    {
        var session = CreateSession();
        var wasCleared = false;
        session.OutputCleared += () => wasCleared = true;

        session.SubmitCommand("clear");

        Assert.Empty(session.Output);
        Assert.True(wasCleared);
    }

    [Fact]
    public void Submitting_unknown_command_returns_helpful_feedback()
    {
        var session = CreateSession();

        session.SubmitCommand("nonsense");

        Assert.Equal("root@nullbyte:~$ nonsense", session.Output[^3].Text);
        Assert.Contains("Unknown command", session.Output[^2].Text);
        Assert.Contains("help", session.Output[^1].Text);
    }

    [Fact]
    public void Blank_commands_are_ignored()
    {
        var session = CreateSession();
        var initialOutputCount = session.Output.Count;

        session.SubmitCommand("   ");

        Assert.Equal(initialOutputCount, session.Output.Count);
    }

    private static TerminalSession CreateSession() =>
        new(new TerminalCommandDispatcher());
}
