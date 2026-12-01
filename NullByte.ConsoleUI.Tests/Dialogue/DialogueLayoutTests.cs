using NullByte.ConsoleUI.Dialogue;
using NullByte.ConsoleUI.Terminal;
using NullByte.Core.Narrative.Dialogue;

namespace NullByte.ConsoleUI.Tests.Dialogue;

public sealed class DialogueLayoutTests
{
    [Fact]
    public void Create_centres_the_complete_block_horizontally_and_vertically()
    {
        var view = new DialogueView(DialogueViewKind.Menu,
            [new DialogueLine(DialogueSpeaker.System, "A short system line.")],
            [new DialogueChoice(1, "First choice"), new DialogueChoice(2, "Second choice")]);

        var layout = DialogueLayout.Create(view, width: 60, height: 20, selectedIndex: 0);

        Assert.Equal(18, layout.Lines.Count);
        var heading = Assert.Single(layout.Lines, line => line.Contains("SYSTEM CHANNEL"));
        Assert.Equal((60 - "SYSTEM CHANNEL".Length) / 2, heading.IndexOf("SYSTEM CHANNEL"));
        Assert.Contains(layout.Lines, line => line.Trim() == "A short system line.");
        Assert.Single(layout.InvertedRows);
        Assert.Null(layout.FocusY);
    }

    [Fact]
    public void Create_wraps_long_text_and_highlights_every_row_of_the_selected_option()
    {
        var view = new DialogueView(DialogueViewKind.Conversation,
            [new DialogueLine(DialogueSpeaker.System, new string('x', 100))],
            [new DialogueChoice(1, new string('y', 100)), new DialogueChoice(2, "Other")]);

        var layout = DialogueLayout.Create(view, width: 30, height: 8, selectedIndex: 0);

        Assert.True(layout.Lines.Count > 6);
        Assert.True(layout.InvertedRows.Count > 1);
        Assert.NotNull(layout.FocusY);
        Assert.All(layout.Lines, line => Assert.True(line.Length <= 30));
    }

    [Fact]
    public void Create_keeps_content_scrollable_instead_of_shrinking_it()
    {
        var view = new DialogueView(DialogueViewKind.Conversation,
            [new DialogueLine(DialogueSpeaker.System, string.Join(' ', Enumerable.Repeat("long", 30)))],
            [new DialogueChoice(1, "Continue")]);

        var layout = DialogueLayout.Create(view, width: 24, height: 6, selectedIndex: 0);

        Assert.True(layout.Lines.Count > 4);
        Assert.NotNull(layout.FocusY);
    }

    [Fact]
    public void Render_uses_the_narrative_cyan_color()
    {
        var view = new DialogueView(DialogueViewKind.Menu, [], [new DialogueChoice(1, "First choice")]);

        var rendered = DialogueRenderer.Render(
            view,
            selectedIndex: 0,
            width: 80,
            height: 24,
            keyHandler: (_, _, _) => null,
            onClose: () => { },
            layoutFactory: (width, height) => DialogueRenderer.Render(
                view, 0, width, height, (_, _, _) => null, () => { }, (_, _) => throw new NotImplementedException()));

        Assert.Equal(ConsoleColor.Cyan, rendered.Color);
    }
}
