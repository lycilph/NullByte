using System.Collections.ObjectModel;

namespace NullByte.Presentation.Terminal;

public sealed class TerminalHistory
{
    private readonly List<string> entries = [];
    private readonly ReadOnlyCollection<string> entriesView;
    private int index = -1;
    private string draft = string.Empty;

    public TerminalHistory()
    {
        entriesView = entries.AsReadOnly();
    }

    public IReadOnlyList<string> Entries => entriesView;

    public bool IsBrowsing => index >= 0;

    public void Record(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return;

        if (entries.Count == 0 || !string.Equals(entries[^1], input, StringComparison.Ordinal))
            entries.Add(input);

        ResetNavigation();
    }

    public string? Previous(string currentInput)
    {
        if (entries.Count == 0)
            return null;

        if (index < 0)
        {
            draft = currentInput;
            index = entries.Count - 1;
        }
        else if (index > 0)
        {
            index--;
        }

        return entries[index];
    }

    public string? Next()
    {
        if (index < 0)
            return null;

        if (index < entries.Count - 1)
        {
            index++;
            return entries[index];
        }

        var original = draft;
        ResetNavigation();
        return original;
    }

    public void ResetNavigation()
    {
        index = -1;
        draft = string.Empty;
    }
}
