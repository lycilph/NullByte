namespace NullByte.Core.Terminal;

/// <summary>
/// Coordinates command-path and command-specific argument completion.
/// </summary>
public sealed class TerminalCommandCompletionService
{
    private readonly TerminalCommandRegistry registry;
    private readonly TerminalCommandLineParser parser;

    public TerminalCommandCompletionService(
        TerminalCommandRegistry registry,
        TerminalCommandLineParser parser)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(parser);

        this.registry = registry;
        this.parser = parser;
    }

    public TerminalCommandCompletionResult Complete(
        string input,
        int cursorPosition,
        TerminalCommandContext commandContext)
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
            && command is ITerminalCommandCompleter completer)
        {
            var context = new TerminalCommandCompletionContext(
                precedingArguments.Skip(consumedTokenCount).ToArray(),
                currentArgument,
                parsed.CurrentArgumentIndex - consumedTokenCount,
                commandContext.Game.Current,
                parsed.QuoteCharacter);

            suggestions = suggestions
                .Concat(completer.GetCompletions(context)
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

        return new TerminalCommandCompletionResult(
            parsed.ReplacementStart,
            parsed.ReplacementLength,
            suggestions);
    }

    private IReadOnlyList<TerminalCommandSuggestion> GetCommandPathSuggestions(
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
            .Select(candidate => new TerminalCommandSuggestion(
                candidate.Path,
                candidate.Tokens[precedingArguments.Count],
                candidate.Command.Descriptor.Description))
            .OrderBy(suggestion => suggestion.DisplayText, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
