namespace NullByte.Core.Terminal;

public interface IRoutineDispatcher
{
    event Action<TerminalOutputEntry>? OutputProduced;
    event Action<TerminalOperationProgress?>? OperationProgressChanged;
    event Action<bool>? AsyncOutputPendingChanged
    {
        add { }
        remove { }
    }
    TerminalOperationProgress? ActiveOperation { get; }
    void CancelActiveOperation() { }
    TerminalResult Dispatch(string command);
    Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default);
}
