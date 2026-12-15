namespace NullByte.Core.Terminal.Commands;

internal sealed class Clear : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("clear", "Clear the terminal output.", "clear", ["cls"], RequiredCapabilityId: "host.controls");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments) =>
        arguments.Count == 0
            ? TerminalResult.Clear()
            : TerminalResult.Continue(new TerminalOutputEntry("Usage: clear", TerminalOutputKind.System));
}
