namespace NullByte.Core.Terminal;

public interface ITerminalSession : IDisposable
{
    string Prompt { get; }
    IReadOnlyList<TerminalOutputEntry> Output { get; }
    bool IsBusy { get; }
    TerminalOperationProgress? ActiveOperation { get; }
    event Action<TerminalOutputEntry>? OutputAdded;
    event Action? PromptChanged;
    event Action<string>? EditorOpenRequested;
    event Action? OutputCleared;
    event Action? OperationStateChanged;
    void SubmitCommand(string command);
    void CancelActiveOperation();
    Task<CompletionResult> CompleteAsync(string input, int cursorPosition, CancellationToken cancellationToken = default);
    void AppendOutput(TerminalOutputEntry entry);
    Task AcknowledgeNarrativeDeliveryAsync(string deliveryId);
}
