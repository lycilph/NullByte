namespace NullByte.Core.Terminal;

/// <summary>
/// Executes one registered terminal command using already-tokenized arguments.
/// </summary>
public interface ITerminalCommand
{
    TerminalCommandDescriptor Descriptor { get; }

    TerminalCommandResult Execute(
        TerminalCommandContext context,
        IReadOnlyList<string> arguments);
}
