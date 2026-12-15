using NullByte.Core.Scripting;

namespace NullByte.Core.Terminal.Commands;

internal sealed class ScriptMemory(
    IScriptLauncher launcher,
    string usage = "mem <filename> [-t <threads>]") : IRoutine, IRoutineCompleter
{
    public RoutineDescriptor Descriptor { get; } =
        new("mem", "Displays the amount of RAM required to run a script.", usage, RequiredCapabilityId: "scripts.inspect",
            Arguments: [new("filename", "Script file to measure.", true)]);

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (!ScriptCommandArguments.TryParse(arguments, allowScriptArgs: false, out var filename, out var threads, out _))
            return ScriptCommandArguments.UsageResult(usage);

        _ = ReportAsync(context, filename, threads);
        return TerminalResult.Continue();
    }

    public Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context) =>
        ScriptFileCompletion.GetAsync(context);

    private async Task ReportAsync(RoutineContext context, string filename, int threads)
    {
        try
        {
            var resolved = await ScriptCommandArguments.ResolveCurrentAsync(context).ConfigureAwait(false);
            if (resolved is null)
            {
                context.PublishOutput(new TerminalOutputEntry("You are not connected to a server.", TerminalOutputKind.System));
                return;
            }

            var path = ScriptCommandArguments.ResolveFilename(resolved.Value.Directory, filename, context);
            if (path is null)
                return;

            var measured = await launcher.MeasureRamAsync(resolved.Value.Details.Hostname, path).ConfigureAwait(false);
            if (!measured.Succeeded)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    measured.FailureMessage ?? $"Could not measure '{path}'.", TerminalOutputKind.System));
                foreach (var diagnostic in measured.Diagnostics)
                    context.PublishOutput(new TerminalOutputEntry(diagnostic.ToString(), TerminalOutputKind.System));
                return;
            }

            context.PublishOutput(new TerminalOutputEntry(
                $"This script requires {measured.RamCost * threads:N2}GB of RAM to run for {threads} thread(s)"));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"mem failed: {exception.Message}", TerminalOutputKind.System));
        }
    }
}
