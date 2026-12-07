namespace NullByte.Core.Terminal;

/// <summary>
/// Coordinates command-name and command-specific argument completion.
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
        IReadOnlyList<TerminalCommandSuggestion> suggestions;

        if (parsed.CurrentArgumentIndex == 0)
        {
            suggestions = registry.Commands
                .Where(command => command.Descriptor.Name.StartsWith(
                    currentArgument, StringComparison.OrdinalIgnoreCase))
                .Select(command => new TerminalCommandSuggestion(
                    command.Descriptor.Name,
                    command.Descriptor.Name,
                    command.Descriptor.Description))
                .ToArray();
        }
        else if (registry.TryGetCommand(parsed.Arguments[0], out var command)
            && command is ITerminalCommandCompleter completer)
        {
            var context = new TerminalCommandCompletionContext(
                parsed.Arguments.Take(parsed.CurrentArgumentIndex).ToArray(),
                currentArgument,
                parsed.CurrentArgumentIndex,
                commandContext.Game.Current,
                parsed.QuoteCharacter);

            suggestions = completer.GetCompletions(context)
                .Where(suggestion => suggestion.ReplacementText.StartsWith(
                    currentArgument, StringComparison.OrdinalIgnoreCase))
                .ToArray();
        }
        else
        {
            suggestions = [];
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
}
