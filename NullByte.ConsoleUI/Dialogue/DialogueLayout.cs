using NullByte.Core.Narrative.Dialogue;

namespace NullByte.ConsoleUI.Dialogue;

/// <summary>Positions and wraps the complete dialogue composition as one centred block.</summary>
public sealed record DialogueLayout(IReadOnlyList<string> Lines, IReadOnlySet<int> InvertedRows, int? FocusY)
{
    private const int HorizontalMargin = 2;

    public static DialogueLayout Create(DialogueView view, int width, int height, int selectedIndex)
    {
        ArgumentNullException.ThrowIfNull(view);
        if (width <= 0 || height <= 0)
            return new DialogueLayout([], new HashSet<int>(), null);

        var textWidth = Math.Max(1, width - HorizontalMargin * 2);
        var content = new List<(string Text, bool Selected)>();
        AddWrapped(content, "SYSTEM CHANNEL", textWidth, false);
        if (view.Lines.Count > 0)
            content.Add((string.Empty, false));

        foreach (var line in view.Lines)
            AddWrapped(content, (line.Speaker == DialogueSpeaker.Player ? "> " : string.Empty) + line.Text,
                textWidth, false);

        if (view.Lines.Count > 0 && view.Choices.Count > 0)
            content.Add((string.Empty, false));

        if (view.Choices.Count == 0)
            AddWrapped(content, view.Kind == DialogueViewKind.Menu
                ? "There is nothing to ask yet."
                : "No replies are available.", textWidth, false);
        else
            for (var index = 0; index < view.Choices.Count; index++)
            {
                var choice = view.Choices[index];
                var tag = choice.Tag is null ? string.Empty : $"  ({choice.Tag})";
                AddWrapped(content, $"{choice.Number}. {choice.Text}{tag}", textWidth, index == selectedIndex);
            }

        var availableHeight = Math.Max(1, height - 2);
        var topPadding = content.Count < availableHeight ? (availableHeight - content.Count) / 2 : 0;
        var rows = new List<string>();
        var inverted = new HashSet<int>();
        for (var index = 0; index < topPadding; index++)
            rows.Add(string.Empty);

        int? focusY = null;
        foreach (var (text, selected) in content)
        {
            var centred = text.Length >= textWidth
                ? text
                : text.PadLeft((textWidth + text.Length) / 2).PadRight(textWidth);
            rows.Add(new string(' ', HorizontalMargin) + centred);
            if (selected)
            {
                inverted.Add(rows.Count - 1);
                focusY ??= rows.Count - 1;
            }
        }

        if (rows.Count <= availableHeight)
        {
            while (rows.Count < availableHeight)
                rows.Add(string.Empty);
            return new DialogueLayout(rows, inverted, null);
        }

        return new DialogueLayout(rows, inverted, focusY);
    }

    private static void AddWrapped(
        ICollection<(string Text, bool Selected)> target,
        string text,
        int width,
        bool selected)
    {
        foreach (var paragraph in text.Replace("\r", string.Empty).Split('\n'))
        {
            if (paragraph.Length == 0)
            {
                target.Add((string.Empty, selected));
                continue;
            }

            var remaining = paragraph.Trim();
            while (remaining.Length > width)
            {
                var split = remaining.LastIndexOf(' ', width);
                if (split <= 0)
                    split = width;
                target.Add((remaining[..split].TrimEnd(), selected));
                remaining = remaining[split..].TrimStart();
            }
            target.Add((remaining, selected));
        }
    }
}
