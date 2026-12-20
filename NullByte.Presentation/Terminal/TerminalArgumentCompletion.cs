namespace NullByte.Presentation.Terminal;

public sealed class TerminalArgumentCompletion
{
    private readonly ITerminalCompletionProvider provider;
    private readonly Func<IReadOnlyList<string>, bool>? isApplicable;

    public TerminalArgumentCompletion(
        ITerminalCompletionProvider provider,
        Func<IReadOnlyList<string>, bool>? isApplicable = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        this.provider = provider;
        this.isApplicable = isApplicable;
    }

    public Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        if (isApplicable is not null && !isApplicable(request.PrecedingArguments))
            return Task.FromResult<IReadOnlyList<string>>([]);

        return provider.GetCandidatesAsync(context, request, cancellationToken);
    }
}
