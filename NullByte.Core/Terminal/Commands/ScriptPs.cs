using NullByte.Core.Scripting;

namespace NullByte.Core.Terminal.Commands;

internal sealed class ScriptPs(IScriptLauncher launcher) : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("ps", "Displays running scripts.", "ps", RequiredCapabilityId: "scripts.inspect");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return ScriptCommandArguments.UsageResult("ps");

        _ = ReportAsync(context);
        return TerminalResult.Continue();
    }

    private async Task ReportAsync(RoutineContext context)
    {
        try
        {
            var resolved = await ScriptCommandArguments.ResolveCurrentAsync(context).ConfigureAwait(false);
            if (resolved is null)
            {
                context.PublishOutput(new TerminalOutputEntry("You are not connected to a server.", TerminalOutputKind.System));
                return;
            }

            var hostname = resolved.Value.Details.Hostname;
            var processes = launcher.ProcessesRunning(hostname);
            if (processes.Count == 0)
            {
                context.PublishOutput(new TerminalOutputEntry($"No scripts are running on {hostname}."));
                return;
            }

            var width = Math.Max(24, processes.Max(process => process.Filename.Length));
            context.PublishOutput(new TerminalOutputEntry($"Scripts running on {hostname}:"));
            context.PublishOutput(new TerminalOutputEntry(
                $"{"Filename".PadRight(width)} {"PID",5} {"Threads",8} {"State",12} Arguments"));

            foreach (var process in processes)
            {
                var scriptArguments = process.Args.Count == 0 ? "" : string.Join(" ", process.Args);
                context.PublishOutput(new TerminalOutputEntry(
                    $"{process.Filename.PadRight(width)} {process.Pid,5} {process.Threads,8} {process.State.ToString(),12} {scriptArguments}"));
            }
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"ps failed: {exception.Message}", TerminalOutputKind.System));
        }
    }
}
