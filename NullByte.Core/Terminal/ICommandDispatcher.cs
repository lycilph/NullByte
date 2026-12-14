namespace NullByte.Core.Terminal;

public interface ICommandDispatcher
{
    event Action<TerminalOutputEntry>? OutputProduced;
    event Action<TerminalOperationProgress?>? OperationProgressChanged;
    event Action<bool>? AsyncOutputPendingChanged;
    TerminalOperationProgress? ActiveOperation { get; }
    TerminalResult Dispatch(string command);
    Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default);
}
