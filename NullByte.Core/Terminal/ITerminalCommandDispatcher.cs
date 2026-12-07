namespace NullByte.Core.Terminal;

public interface ITerminalCommandDispatcher
{
    event Action<TerminalOutputEntry>? OutputProduced;
    event Action<TerminalOperationProgress?>? OperationProgressChanged;
    TerminalOperationProgress? ActiveOperation { get; }
    TerminalCommandResult Dispatch(string command);
    TerminalCommandCompletionResult Complete(string input, int cursorPosition);
}
