namespace NullByte.Core.Terminal;

/// <summary>Supplies asynchronous, query-backed argument completions for a terminal command.</summary>
public interface ICommandCompleter
{
    Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(
        CompletionContext context);
}
