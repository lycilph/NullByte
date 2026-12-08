namespace NullByte.Core.Terminal;

/// <summary>
/// Supplies argument completions for a terminal command.
/// </summary>
public interface ICommandCompleter
{
    IReadOnlyList<CommandSuggestion> GetCompletions(
        CompletionContext context);
}
