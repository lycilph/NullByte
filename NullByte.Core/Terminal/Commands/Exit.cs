using NullByte.Core.Lifecycle;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Exit(IApplicationLifetime applicationLifetime) : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("exit", "Exits the game.", "exit", ["quit", "bye"], RequiredCapabilityId: "host.controls");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count > 0)
        {
            return TerminalResult.Continue(
                new TerminalOutputEntry($"Usage: {Descriptor.Usage}", TerminalOutputKind.System));
        }

        applicationLifetime.RequestShutdown();

        return TerminalResult.Continue(
            new TerminalOutputEntry("Shutting down...", TerminalOutputKind.System));
    }
}
