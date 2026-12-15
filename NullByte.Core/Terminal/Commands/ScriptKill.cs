using NullByte.Core.Scripting;

namespace NullByte.Core.Terminal.Commands;

internal sealed class ScriptKill(IScriptLauncher launcher) : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("kill", "Stops the specified script process.", "kill <pid>", RequiredCapabilityId: "scripts.control",
            Arguments: [new("pid", "Process id to stop.", true)]);

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return ScriptCommandArguments.UsageResult("kill <pid>");

        if (!int.TryParse(arguments[0], out var pid) || pid < 0)
        {
            return TerminalResult.Continue(new TerminalOutputEntry(
                $"Not a valid pid: [{arguments[0]}]", TerminalOutputKind.System));
        }

        var result = launcher.Kill(pid);
        return TerminalResult.Continue(new TerminalOutputEntry(
            $"Killing process {pid}... {result}", result ? TerminalOutputKind.System : TerminalOutputKind.System));
    }
}
