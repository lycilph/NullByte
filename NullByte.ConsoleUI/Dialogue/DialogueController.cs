using NullByte.ConsoleUI.Terminal;
using NullByte.Core.Narrative.Dialogue;

namespace NullByte.ConsoleUI.Dialogue;

/// <summary>Owns the interactive SYSTEM dialogue screen.</summary>
public sealed class DialogueController(DialogueService dialogue, IGameTerminal terminal)
{
    public FullScreenSession Open()
    {
        var view = dialogue.Open();
        var selectedIndex = 0;

        FullScreenView Build(int width, int height)
            => DialogueRenderer.Render(view, selectedIndex, width, height, HandleKey, dialogue.Close, Build);

        FullScreenView? HandleKey(ConsoleKeyInfo key, int width, int height)
        {
            if (key.Key == ConsoleKey.Escape)
                return null;

            if (view.Choices.Count == 0)
                return Build(width, height);

            if (key.Key == ConsoleKey.UpArrow)
            {
                selectedIndex = (selectedIndex - 1 + view.Choices.Count) % view.Choices.Count;
                return Build(width, height);
            }

            if (key.Key == ConsoleKey.DownArrow)
            {
                selectedIndex = (selectedIndex + 1) % view.Choices.Count;
                return Build(width, height);
            }

            int? number = key.Key switch
            {
                ConsoleKey.Enter => view.Choices[selectedIndex].Number,
                ConsoleKey.D1 or ConsoleKey.NumPad1 => 1,
                ConsoleKey.D2 or ConsoleKey.NumPad2 => 2,
                ConsoleKey.D3 or ConsoleKey.NumPad3 => 3,
                ConsoleKey.D4 or ConsoleKey.NumPad4 => 4,
                ConsoleKey.D5 or ConsoleKey.NumPad5 => 5,
                ConsoleKey.D6 or ConsoleKey.NumPad6 => 6,
                ConsoleKey.D7 or ConsoleKey.NumPad7 => 7,
                ConsoleKey.D8 or ConsoleKey.NumPad8 => 8,
                ConsoleKey.D9 or ConsoleKey.NumPad9 => 9,
                _ => null
            };

            if (number is not { } choiceNumber)
                return Build(width, height);

            var next = dialogue.Choose(choiceNumber);
            if (next is null)
                return Build(width, height);

            view = next;
            selectedIndex = 0;
            return Build(width, height);
        }

        // Initial dimensions are placeholders; the terminal renderer rebuilds the view using the actual size.
        return terminal.ShowFullScreen(Build(80, 24));
    }
}
