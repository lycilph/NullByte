namespace NullByte.Core.Terminal;

public interface ITerminalSession
{
    string Prompt { get; }
    IReadOnlyList<TerminalOutputEntry> Output { get; }
    bool IsBusy { get; }
    TerminalOperationProgress? ActiveOperation { get; }
    event Action<TerminalOutputEntry>? OutputAdded;
    event Action? OutputCleared;
    event Action? OperationStateChanged;
    void SubmitCommand(string command);
    TerminalCommandCompletionResult Complete(string input, int cursorPosition);
    void AppendOutput(TerminalOutputEntry entry);
}
