namespace NullByte.Core.Terminal;

/// <summary>
/// Supplies argument completions for a terminal command.
/// </summary>
public interface ITerminalCommandCompleter
{
    IReadOnlyList<TerminalCommandSuggestion> GetCompletions(
        TerminalCommandCompletionContext context);
}
