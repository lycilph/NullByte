namespace NullByte.Presentation.Terminal;

public interface ITerminalCompletionProvider
{
    Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken);
}
