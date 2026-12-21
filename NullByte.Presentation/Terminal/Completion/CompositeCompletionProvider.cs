namespace NullByte.Presentation.Terminal;

public sealed class CompositeCompletionProvider : ITerminalCompletionProvider
{
    private readonly IReadOnlyList<ITerminalCompletionProvider> providers;

    public CompositeCompletionProvider(params ITerminalCompletionProvider[] providers)
    {
        ArgumentNullException.ThrowIfNull(providers);
        this.providers = providers;
    }

    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var candidates = new List<string>();
        foreach (var provider in providers)
        {
            var resolved = await provider
                .GetCandidatesAsync(context, request, cancellationToken)
                .ConfigureAwait(false);
            candidates.AddRange(resolved);
        }

        return candidates;
    }
}
