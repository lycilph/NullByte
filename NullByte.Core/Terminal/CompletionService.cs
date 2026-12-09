namespace NullByte.Core.Terminal;

/// <summary>
/// Coordinates command-path and command-specific argument completion.
/// </summary>
public sealed class CompletionService
{
    private readonly CommandRegistry registry;
    private readonly CommandLineParser parser;

    public CompletionService(
        CommandRegistry registry,
        CommandLineParser parser)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(parser);

        this.registry = registry;
        this.parser = parser;
    }

    public async Task<CompletionResult> CompleteAsync(
        string input,
        int cursorPosition,
        CommandContext commandContext,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(commandContext);

        var parsed = parser.ParseForCompletion(input, cursorPosition);
        var currentArgument = parsed.Arguments[parsed.CurrentArgumentIndex];
        var precedingArguments = parsed.Arguments
            .Take(parsed.CurrentArgumentIndex)
            .ToArray();

        var suggestions = GetCommandPathSuggestions(
            precedingArguments,
            currentArgument);

        if (registry.TryResolveCommand(
            precedingArguments,
            out var command,
            out var consumedTokenCount)
            && command is ICommandCompleter completer)
        {
            var context = new CompletionContext(
                precedingArguments.Skip(consumedTokenCount).ToArray(),
                currentArgument,
                parsed.CurrentArgumentIndex - consumedTokenCount,
                commandContext.Queries,
                parsed.QuoteCharacter,
                cancellationToken);

            suggestions = suggestions
                .Concat((await completer.GetCompletionsAsync(context).ConfigureAwait(false))
                    .Where(suggestion => suggestion.ReplacementText.StartsWith(
                        currentArgument, StringComparison.OrdinalIgnoreCase)))
                .ToArray();
        }

        if (parsed.QuoteCharacter is char quote)
        {
            var quoteText = quote.ToString();
            suggestions = suggestions
                .Select(suggestion => suggestion with
                {
                    ReplacementText = quoteText + suggestion.ReplacementText + quoteText
                })
                .ToArray();
        }

        return new CompletionResult(
            parsed.ReplacementStart,
            parsed.ReplacementLength,
            suggestions);
    }

    private IReadOnlyList<CommandSuggestion> GetCommandPathSuggestions(
        IReadOnlyList<string> precedingArguments,
        string currentArgument)
    {
        return registry.Commands
            .SelectMany(command =>
            {
                var paths = new[] { command.Descriptor.Name }
                    .Concat(command.Descriptor.Aliases ?? []);

                return paths.Select(path => new
                {
                    Command = command,
                    Path = path,
                    Tokens = path.Split(
                        (char[]?)null,
                        StringSplitOptions.RemoveEmptyEntries)
                });
            })
            .Where(candidate =>
                precedingArguments.Count < candidate.Tokens.Length
                && precedingArguments
                    .Select((argument, index) => string.Equals(
                        argument,
                        candidate.Tokens[index],
                        StringComparison.OrdinalIgnoreCase))
                    .All(matches => matches)
                && candidate.Tokens[precedingArguments.Count].StartsWith(
                    currentArgument,
                    StringComparison.OrdinalIgnoreCase))
            .Select(candidate => new CommandSuggestion(
                candidate.Path,
                candidate.Tokens[precedingArguments.Count],
                candidate.Command.Descriptor.Description))
            .OrderBy(suggestion => suggestion.DisplayText, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
