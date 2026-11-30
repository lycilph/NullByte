namespace NullByte.ConsoleUI.Terminal;

/// <summary>
/// A modal, nano-style editor for one text. While it is open it owns the keyboard and the whole
/// screen; <see cref="Completed"/> finishes with the text the player chose to keep.
/// </summary>
/// <remarks>
/// Not thread-safe. Driven by the terminal UI loop only. The task is the only thing other threads touch.
/// </remarks>
internal sealed class TextEditor
{
    private readonly TaskCompletionSource<string> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    // What a player who leaves without saving gets back: the text as it was last written out.
    private string savedContent;
    private Question? question;

    private enum Question
    {
        ClearBuffer,
        SaveOnExit
    }

    public TextEditor(string filename, string content)
    {
        ArgumentException.ThrowIfNullOrEmpty(filename);

        Filename = filename;
        savedContent = content ?? string.Empty;
        Buffer = new TextBuffer(content);
    }

    public string Filename { get; }

    public TextBuffer Buffer { get; }

    /// <summary>Gets what the status line says, or an empty text when it shows the cursor position.</summary>
    public string Status { get; private set; } = string.Empty;

    public bool IsFinished => completion.Task.IsCompleted;

    /// <summary>Gets a task that finishes with the text to keep, or is canceled if the terminal closes first.</summary>
    public Task<string> Completed => completion.Task;

    /// <summary>Gives up: the task is canceled and no text is returned.</summary>
    public void Cancel() => completion.TrySetCanceled();

    /// <summary>Applies a key. Returns whether the screen has to be redrawn.</summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        if (IsFinished)
            return false;

        if (question is { } asked)
        {
            Answer(asked, key);
            return true;
        }

        if ((key.Modifiers & ConsoleModifiers.Control) != 0)
        {
            switch (key.Key)
            {
                case ConsoleKey.O:
                    WriteOut();
                    return true;

                case ConsoleKey.C:
                    Ask(Question.ClearBuffer, "Clear entire file? (Y)es / (N)o");
                    return true;

                case ConsoleKey.X:
                    Exit();
                    return true;
            }
        }

        Status = string.Empty;
        Buffer.HandleKey(key);
        return true;
    }

    private void WriteOut()
    {
        savedContent = Buffer.Text;
        Buffer.MarkClean();
        Status = $"[ Wrote {Buffer.Lines.Count} lines to {Filename} ]";
    }

    private void Exit()
    {
        if (!Buffer.IsDirty)
            Finish(Discarded());
        else
            Ask(Question.SaveOnExit, "Save modified buffer? (Y)es / (N)o / (C)ancel");
    }

    private void Ask(Question asked, string text)
    {
        question = asked;
        Status = text;
    }

    private void Answer(Question asked, ConsoleKeyInfo key)
    {
        question = null;

        switch (asked)
        {
            case Question.ClearBuffer when key.Key == ConsoleKey.Y:
                Buffer.Clear();
                Status = "[ Buffer cleared ]";
                break;

            case Question.SaveOnExit when key.Key == ConsoleKey.Y:
                Finish(Buffer.Text);
                break;

            case Question.SaveOnExit when key.Key == ConsoleKey.N:
                Finish(Discarded());
                break;

            default:
                Status = "[ Cancelled ]";
                break;
        }
    }

    private string Discarded() => string.IsNullOrWhiteSpace(savedContent) ? string.Empty : savedContent;

    private void Finish(string result)
    {
        Status = string.Empty;
        completion.TrySetResult(result);
    }
}
