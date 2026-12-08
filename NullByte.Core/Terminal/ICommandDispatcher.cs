namespace NullByte.Core.Terminal;

public interface ICommandDispatcher
{
    event Action<TerminalOutputEntry>? OutputProduced;
    event Action<TerminalOperationProgress?>? OperationProgressChanged;
    TerminalOperationProgress? ActiveOperation { get; }
    TerminalResult Dispatch(string command);
    CompletionResult Complete(string input, int cursorPosition);
}
