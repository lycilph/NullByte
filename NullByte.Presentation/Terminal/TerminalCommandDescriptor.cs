namespace NullByte.Presentation.Terminal;

public sealed class TerminalCommandDescriptor
{
    private readonly string helpLine;
    private readonly Func<bool> isAvailable;
    private readonly Func<bool> isCompletionAvailable;
    private readonly Func<IReadOnlyList<string>, CancellationToken, Task<IReadOnlyList<TerminalEntry>>> executeAsync;
    private readonly IReadOnlyList<TerminalArgumentCompletion> arguments;
    private readonly bool repeatLastArgument;

    public TerminalCommandDescriptor(
        string name,
        string helpLine,
        Func<bool> isAvailable,
        Func<IReadOnlyList<string>, CancellationToken, Task<IReadOnlyList<TerminalEntry>>> executeAsync,
        IReadOnlyList<TerminalArgumentCompletion>? arguments = null,
        Func<bool>? isCompletionAvailable = null,
        bool repeatLastArgument = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(helpLine);
        ArgumentNullException.ThrowIfNull(isAvailable);
        ArgumentNullException.ThrowIfNull(executeAsync);
        Name = name;
        this.helpLine = helpLine;
        this.isAvailable = isAvailable;
        this.executeAsync = executeAsync;
        this.arguments = arguments?.ToArray() ?? [];
        this.repeatLastArgument = repeatLastArgument;
        this.isCompletionAvailable = isCompletionAvailable ?? isAvailable;
    }

    public string Name { get; }

    public string HelpLine => helpLine;

    public bool IsAvailable() => isAvailable();

    public bool IsCompletionAvailable() => isCompletionAvailable();

    public Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken) =>
        executeAsync(arguments, cancellationToken);

    public async Task<IReadOnlyList<string>> GetArgumentCandidatesAsync(
        TerminalCompletionContext context,
        IReadOnlyList<string> precedingArguments,
        int argumentIndex,
        string currentToken,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(precedingArguments);

        if (!IsCompletionAvailable() || argumentIndex < 0 || arguments.Count == 0 ||
            (argumentIndex >= arguments.Count && !repeatLastArgument))
            return [];

        var request = new TerminalCompletionRequest(currentToken, argumentIndex, precedingArguments);
        var candidates = await arguments[Math.Min(argumentIndex, arguments.Count - 1)]
            .GetCandidatesAsync(context, request, cancellationToken)
            .ConfigureAwait(false);
        return TerminalCandidates.Normalize(candidates);
    }
}
