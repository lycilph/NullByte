using NullByte.ConsoleUI.Tests.Infrastructure;
using NullByte.Core.Narrative;

namespace NullByte.ConsoleUI.Tests;

public sealed class NarrativeMessageQueueTests
{
    private readonly FakeTerminal terminal = new();
    private readonly NarrativeMessageQueue queue;

    public NarrativeMessageQueueTests()
    {
        queue = new NarrativeMessageQueue(terminal);
    }

    private static NarrativeMessage Message(string text) => new("test", text);

    [Fact]
    public void A_message_is_written_at_once_when_no_command_is_running()
    {
        queue.Publish(Message("Background event."));

        Assert.Equal(["Background event."], terminal.Lines);
    }

    [Fact]
    public void A_message_published_during_a_command_comes_after_the_commands_own_output()
    {
        queue.BeginCommand();

        terminal.WriteLine("Started.");
        queue.Publish(Message("SYSTEM speaks."));
        terminal.WriteLine("Progress 50%.");
        terminal.WriteLine("Done.");

        Assert.Equal(["Started.", "Progress 50%.", "Done."], terminal.Lines);

        queue.EndCommand();

        Assert.Equal(["Started.", "Progress 50%.", "Done.", "", "SYSTEM speaks."], terminal.Lines);
    }

    [Fact]
    public void Held_messages_keep_the_order_they_were_published_in()
    {
        queue.BeginCommand();
        queue.Publish(Message("First."));
        queue.Publish(Message("Second."));

        queue.EndCommand();

        Assert.Equal(["", "First.", "", "Second."], terminal.Lines);
    }

    [Fact]
    public void A_held_message_is_written_only_once()
    {
        queue.BeginCommand();
        queue.Publish(Message("Once."));
        queue.EndCommand();
        queue.BeginCommand();
        queue.EndCommand();

        Assert.Equal(["", "Once."], terminal.Lines);
    }

    [Fact]
    public void After_a_command_ends_new_messages_are_written_at_once_again()
    {
        queue.BeginCommand();
        queue.EndCommand();

        queue.Publish(Message("Later."));

        Assert.Equal(["Later."], terminal.Lines);
    }

    [Fact]
    public void Ending_a_command_that_held_nothing_writes_nothing()
    {
        queue.BeginCommand();
        terminal.WriteLine("Output.");
        queue.EndCommand();

        Assert.Equal(["Output."], terminal.Lines);
    }
}
