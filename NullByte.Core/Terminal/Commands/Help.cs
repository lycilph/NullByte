namespace NullByte.Core.Terminal.Commands;

internal sealed class Help(RoutineRegistry registry) : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("help", "Show the available terminal commands.", "help", RequiredCapabilityId: "host.controls");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: help", TerminalOutputKind.System));

        var commands = registry.Commands;
        var usageWidth = commands.Max(command => command.Descriptor.Usage.Length);
        var output = new List<TerminalOutputEntry>
        {
            new("Available commands:", TerminalOutputKind.System)
        };

        foreach (var command in commands)
        {
            var aliases = command.Descriptor.Aliases?.Count > 0
                ? $" [{string.Join(", ", command.Descriptor.Aliases)}]"
                : string.Empty;
            output.Add(new TerminalOutputEntry(
                $"  {command.Descriptor.Usage.PadRight(usageWidth)} {command.Descriptor.Description}{aliases}"));
        }

        return new TerminalResult(false, output);
    }
}
