using NullByte.Core.Scripting;

namespace NullByte.Core.Terminal.Commands;

internal sealed class ScriptFree(IScriptLauncher launcher) : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("free", "Check the current server's memory (RAM) usage.", "free", RequiredCapabilityId: "scripts.inspect");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return ScriptCommandArguments.UsageResult("free");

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

            var maximum = resolved.Value.Details.RamGb;
            var used = launcher.GetUsedRam(resolved.Value.Details.Hostname);
            var free = Math.Max(0, maximum - used);
            var percent = maximum > 0 ? used / maximum * 100 : 0;
            context.PublishOutput(new TerminalOutputEntry($"Total: {maximum,11:N2}GB"));
            context.PublishOutput(new TerminalOutputEntry($"Used: {used,12:N2}GB ({percent:N2}%)"));
            context.PublishOutput(new TerminalOutputEntry($"Available: {free,7:N2}GB"));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"free failed: {exception.Message}", TerminalOutputKind.System));
        }
    }
}
