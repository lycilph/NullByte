namespace NullByte.Core.Terminal;

/// <summary>
/// Executes one registered terminal command using already-tokenized arguments.
/// </summary>
public interface IRoutine
{
    RoutineDescriptor Descriptor { get; }

    TerminalResult Execute(
        RoutineContext context,
        IReadOnlyList<string> arguments);
}
