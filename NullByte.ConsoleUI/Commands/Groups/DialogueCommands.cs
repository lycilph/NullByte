using NullByte.ConsoleUI.Terminal;
using NullByte.Core.Narrative.Dialogue;

namespace NullByte.ConsoleUI.Commands.Groups;

/// <summary>
/// The console adapter for SYSTEM's dialogue channel. Dialogue rules and progression remain in Core;
/// this class presents each response and translates terminal selections into service choices.
/// </summary>
public sealed class DialogueCommands(DialogueService dialogue, IGameTerminal terminal) : ICommandGroup
{
    private const string Usage = "system";
    private const string Footer = "↑/↓ move · 1–9, 0 select · Enter confirm · Esc close";

    public void Register(CommandRegistry registry)
    {
        registry.Register(new CommandDefinition(
            "system",
            Usage,
            "Open a full-screen channel to SYSTEM.",
            HandleAsync));
    }

    private async Task HandleAsync(IReadOnlyList<string> arguments)
    {
        var view = dialogue.Open();
        var session = terminal.ShowFullScreen(BuildView(view));

        using (session)
        {
            while (true)
            {
                var selection = await session.Selection;

                if (selection is null)
                {
                    dialogue.Close();
                    return;
                }

                // The terminal returns a zero-based index; DialogueService uses the displayed one-based number.
                view = dialogue.Choose(selection.Value + 1)!;
                if (view is null)
                {
                    dialogue.Close();
                    return;
                }

                // Each response replaces the previous screen content. Keep the same fullscreen
                // session alive so the terminal does not briefly restore the normal view.
                await terminal.UpdateFullScreenAsync(session, BuildView(view));
            }
        }
    }

    private static FullScreenView BuildView(DialogueView view)
    {
        var (lines, selectableLines) = BuildLines(view);
        return new FullScreenView(
            "SYSTEM CHANNEL",
            lines,
            Footer,
            FocusY: lines.Count,
            SelectableLines: selectableLines,
            WrapLines: true);
    }

    private static (IReadOnlyList<string> Lines, IReadOnlyList<int> SelectableLines) BuildLines(
        DialogueView view)
    {
        var lines = view.Lines
            .SelectMany(line =>
            {
                var prefix = line.Speaker == DialogueSpeaker.Player ? "> " : string.Empty;
                return line.Text.Split('\n').Select(text => prefix + text);
            })
            .ToList();
        var selectableLines = new List<int>();

        if (view.Kind == DialogueViewKind.Menu && view.Choices.Count == 0)
            lines.Add("There is nothing to ask yet.");

        foreach (var choice in view.Choices)
        {
            var tag = choice.Tag is null ? string.Empty : $"  ({choice.Tag})";
            selectableLines.Add(lines.Count);
            lines.Add($"  {choice.Number}. {choice.Text}{tag}");
        }

        return (lines, selectableLines);
    }
}
