namespace NullByte.Core.Terminal;

public interface ICommandDispatcher
{
    event Action<TerminalOutputEntry>? OutputProduced;
    event Action? PromptChanged;
    event Action<string>? EditorRequested;
    event Action<TerminalOperationProgress?>? OperationProgressChanged;
    TerminalOperationProgress? ActiveOperation { get; }
    TerminalResult Dispatch(string command);
    Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default);
}
