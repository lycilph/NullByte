using NullByte.Core.Scripting;

namespace NullByte.Core.Terminal.Commands;

internal sealed class ScriptKillAll(IScriptLauncher launcher) : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("killall", "Stops all running scripts.", "killall", RequiredCapabilityId: "scripts.control");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return ScriptCommandArguments.UsageResult("killall");

        var killed = launcher.KillAll();
        return TerminalResult.Continue(new TerminalOutputEntry(
            $"Killing all processes... [{killed} processes killed]", TerminalOutputKind.System));
    }
}
