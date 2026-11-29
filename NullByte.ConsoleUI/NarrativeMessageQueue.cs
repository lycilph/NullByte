using NullByte.Core.Narrative;
using NullByte.Core.Services;

namespace NullByte.ConsoleUI;

/// <summary>
/// Decides when narrative messages reach the screen. While a command owns the console its own output
/// comes first: messages published in the meantime (by a milestone, a script, a live panel) wait and are
/// written when the command is done. With no command running they are written straight away.
/// </summary>
public sealed class NarrativeMessageQueue(IGameOutput output)
{
    private readonly object gate = new();
    private readonly List<string> held = [];
    private bool commandRunning;

    /// <summary>Marks the start of a command. Messages published until <see cref="EndCommand"/> are held back.</summary>
    public void BeginCommand()
    {
        lock (gate)
            commandRunning = true;
    }

    /// <summary>Takes a published message: writes it now, or holds it if a command is running.</summary>
    public void Publish(NarrativeMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);

        lock (gate)
        {
            if (commandRunning)
            {
                held.Add(message.Text);
                return;
            }
        }

        output.WriteNarrativeLine(message.Text);
    }

    /// <summary>Marks the end of a command and writes the held messages, in the order they were published.</summary>
    public void EndCommand()
    {
        string[] pending;

        lock (gate)
        {
            commandRunning = false;
            pending = [.. held];
            held.Clear();
        }

        foreach (var text in pending)
        {
            output.WriteLine();
            output.WriteNarrativeLine(text);
        }
    }
}
