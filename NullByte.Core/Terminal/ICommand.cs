namespace NullByte.Core.Terminal;

/// <summary>
/// Executes one registered terminal command using already-tokenized arguments.
/// </summary>
public interface ICommand
{
    CommandDescriptor Descriptor { get; }

    TerminalResult Execute(
        CommandContext context,
        IReadOnlyList<string> arguments);
}
