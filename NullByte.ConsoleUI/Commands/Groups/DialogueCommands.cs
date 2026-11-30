using System.Globalization;
using NullByte.Core.Narrative.Dialogue;
using NullByte.Core.Services;
using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Commands.Groups;

/// <summary>
/// The console adapter for the channel to SYSTEM. It only renders what <see cref="DialogueService"/> hands back:
/// the conversation rules, the numbering and what counts as finished all live in Core.
/// </summary>
public sealed class DialogueCommands(DialogueService dialogue, IGameOutput output) : ICommandGroup
{
    private const string Usage = "system [<number>|close]";

    public void Register(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition(
            "system",
            Usage,
            "Open a channel to SYSTEM, pick an option by number, or close the channel.",
            HandleAsync)
        {
            MaxArgs = 1,
            Completions = [new ArgumentCompletion { ArgumentIndex = 0, Values = ["close"] }]
        });
    }

    private Task HandleAsync(IReadOnlyList<string> arguments)
    {
        if (arguments.Count == 0)
        {
            var opening = !dialogue.IsOpen;
            Show(dialogue.Open(), showHeader: opening);
            return Task.CompletedTask;
        }

        var argument = arguments[0];

        if (argument.Equals("close", StringComparison.OrdinalIgnoreCase) || argument == "0")
        {
            Close();
            return Task.CompletedTask;
        }

        if (!int.TryParse(argument, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
        {
            output.WriteLine($"Usage: {Usage}");
            return Task.CompletedTask;
        }

        if (!dialogue.IsOpen)
        {
            output.WriteLine("The channel is not open. Use 'system' to open it.");
            return Task.CompletedTask;
        }

        if (dialogue.Choose(number) is not { } view)
        {
            output.WriteLine($"There is no option {number}. Use 'system' to see the options again.");
            return Task.CompletedTask;
        }

        Show(view, showHeader: false);
        return Task.CompletedTask;
    }

    private void Close()
    {
        if (!dialogue.IsOpen)
        {
            output.WriteLine("The channel is not open.");
            return;
        }

        dialogue.Close();
        output.WriteLine("SYSTEM channel closed.");
    }

    private void Show(DialogueView view, bool showHeader)
    {
        if (showHeader)
        {
            output.WriteNarrativeLine("SYSTEM CHANNEL");
            output.WriteLine();
        }

        foreach (var line in view.Lines)
        {
            if (line.Speaker == DialogueSpeaker.System)
                output.WriteNarrativeLine(line.Text);
            else
                output.WriteLine($"> {line.Text}");
        }

        if (view.Lines.Count > 0)
            output.WriteLine();

        if (view.Kind == DialogueViewKind.Menu && view.Choices.Count == 0)
            output.WriteLine("There is nothing to ask yet.");

        foreach (var choice in view.Choices)
        {
            var tag = choice.Tag is null ? string.Empty : $"  ({choice.Tag})";
            output.WriteLine($"  {choice.Number}. {choice.Text}{tag}");
        }

        if (view.Choices.Count > 0)
            output.WriteLine();

        output.WriteLine(view.Kind == DialogueViewKind.Menu
            ? "Pick an option with: system <number>. Leave with: system close"
            : "Reply with: system <number>. Leave with: system close (the query stays pending)");
    }
}
