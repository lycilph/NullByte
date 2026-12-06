namespace NullByte.Core.Terminal;

/// <summary>
/// Dispatches the small set of commands supported before the game runtime exists.
/// </summary>
public sealed class TerminalCommandDispatcher : ITerminalCommandDispatcher
{
    public event Action<TerminalOutputEntry>? OutputProduced
    {
        add { }
        remove { }
    }

    public TerminalCommandResult Dispatch(string command)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(command);

        return command.Trim().ToLowerInvariant() switch
        {
            "help" => TerminalCommandResult.Continue(
                new TerminalOutputEntry("Available commands:", TerminalOutputKind.Narrative),
                new TerminalOutputEntry("  help   Show this command list."),
                new TerminalOutputEntry("  clear  Clear the terminal output.")),
            "clear" => TerminalCommandResult.Clear(),
            _ => TerminalCommandResult.Continue(
                new TerminalOutputEntry($"Unknown command: {command}", TerminalOutputKind.System),
                new TerminalOutputEntry("Type 'help' to see the available commands.", TerminalOutputKind.System))
        };
    }
}
