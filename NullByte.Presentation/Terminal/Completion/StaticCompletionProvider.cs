namespace NullByte.Presentation.Terminal;

public sealed class StaticCompletionProvider : ITerminalCompletionProvider
{
    private readonly IReadOnlyList<string> candidates;

    public StaticCompletionProvider(IEnumerable<string> candidates)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        this.candidates = candidates.ToArray();
    }

    public Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken) =>
        Task.FromResult(candidates);
}
