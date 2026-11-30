using System.Text;
using NullByte.ConsoleUI.Terminal.TabCompletion;

namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// The input line: the prompt, the text being typed, the cursor, recall of earlier input and tab completion.
/// </summary>
/// <remarks>
/// Not thread-safe. Owned and used by the terminal UI loop only. Knows nothing about the console:
/// it is given keys and reports what changed.
/// </remarks>
internal sealed class LineEditor
{
    private readonly StringBuilder input = new();
    private readonly InputHistory history;
    private readonly Action<string> submit;
    private readonly Action<string> echo;

    /// <param name="prompt">The prompt shown before the typed text.</param>
    /// <param name="history">Previously submitted lines.</param>
    /// <param name="submit">Receives each submitted command line.</param>
    /// <param name="echo">Receives lines that belong in the output history (the echoed command, completion candidates).</param>
    public LineEditor(string prompt, InputHistory history, Action<string> submit, Action<string> echo)
    {
        Prompt = prompt;
        this.history = history;
        this.submit = submit;
        this.echo = echo;
    }

    public string Prompt { get; set; }

    public ICompletionProvider? CompletionProvider { get; set; }

    /// <summary>Gets whether keys are edited. It is off while a command owns the console.</summary>
    public bool IsEnabled { get; private set; } = true;

    public string Text => input.ToString();

    public int CursorIndex { get; private set; }

    /// <summary>Turns editing on or off. Turning it off throws away what was typed.</summary>
    public void SetEnabled(bool enabled)
    {
        IsEnabled = enabled;

        if (enabled)
            return;

        input.Clear();
        CursorIndex = 0;
        history.ResetNavigation();
    }

    /// <summary>Applies a key to the line. Returns whether anything visible changed.</summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        switch (key.Key)
        {
            case ConsoleKey.Enter:
                Submit();
                return true;

            case ConsoleKey.Backspace:
                if (CursorIndex == 0)
                    return false;

                input.Remove(CursorIndex - 1, 1);
                CursorIndex--;
                history.ResetNavigation();
                return true;

            case ConsoleKey.Delete:
                if (CursorIndex >= input.Length)
                    return false;

                input.Remove(CursorIndex, 1);
                history.ResetNavigation();
                return true;

            case ConsoleKey.LeftArrow:
                return CursorIndex > 0 && MoveCursor(CursorIndex - 1);

            case ConsoleKey.RightArrow:
                return CursorIndex < input.Length && MoveCursor(CursorIndex + 1);

            case ConsoleKey.Home:
                return MoveCursor(0);

            case ConsoleKey.End:
                return MoveCursor(input.Length);

            case ConsoleKey.Escape:
                var hadText = input.Length > 0;
                input.Clear();
                CursorIndex = 0;
                history.ResetNavigation();
                return hadText;

            case ConsoleKey.UpArrow:
                return Replace(history.Previous(input.ToString()));

            case ConsoleKey.DownArrow:
                return Replace(history.Next());

            case ConsoleKey.Tab:
                return CompleteInput();

            default:
                if (char.IsControl(key.KeyChar))
                    return false;

                input.Insert(CursorIndex, key.KeyChar);
                CursorIndex++;
                history.ResetNavigation();
                return true;
        }
    }

    private bool MoveCursor(int index)
    {
        if (CursorIndex == index)
            return false;

        CursorIndex = index;
        return true;
    }

    private void Submit()
    {
        var command = input.ToString();

        if (!string.IsNullOrWhiteSpace(command))
        {
            // Echo the submitted command into the output history.
            echo($"{Prompt}{command}");
            submit(command);
        }

        history.Add(command);

        input.Clear();
        CursorIndex = 0;
    }

    private bool Replace(string? text)
    {
        if (text is null)
            return false;

        input.Clear();
        input.Append(text);
        CursorIndex = input.Length;

        return true;
    }

    private bool CompleteInput()
    {
        if (CompletionProvider is null)
            return false;

        var current = input.ToString();
        var result = CompletionProvider.Complete(current, CursorIndex);

        if (!result.HasCandidates)
            return false;

        var replaced = current.Substring(result.ReplaceStart, result.ReplaceLength);
        var extended = !string.Equals(replaced, result.Replacement, StringComparison.Ordinal);

        if (extended)
        {
            input.Remove(result.ReplaceStart, result.ReplaceLength);
            input.Insert(result.ReplaceStart, result.Replacement);
            CursorIndex = result.ReplaceStart + result.Replacement.Length;
            history.ResetNavigation();
        }

        // Still ambiguous and nothing more could be typed for the user:
        // show the options, like a shell does on a second Tab.
        if (!extended && result.Candidates.Count > 1)
        {
            echo($"{Prompt}{current}");
            echo(string.Join("  ", result.Candidates));
            extended = true;
        }

        return extended;
    }
}
