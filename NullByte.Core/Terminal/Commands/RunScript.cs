using NullByte.Core.Scripting;

namespace NullByte.Core.Terminal.Commands;

internal sealed class RunScript(
    IScriptLauncher launcher,
    string name = "run",
    string usage = "run <filename> [-t <threads>] [args...]") : IRoutine, IRoutineCompleter
{
    public RoutineDescriptor Descriptor { get; } =
        new(name, "Run a script, optionally with several threads.", usage, RequiredCapabilityId: "scripts.execute",
            Arguments: [new("filename", "Script file to run.", true), new("[args...]", "Arguments passed to the script.", false)]);

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (!ScriptCommandArguments.TryParse(arguments, allowScriptArgs: true, out var filename, out var threads, out var scriptArgs))
            return ScriptCommandArguments.UsageResult(usage);

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportAsync(context, filename, threads, scriptArgs, outputSequence);
        return TerminalResult.Continue();
    }

    public Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context) =>
        ScriptFileCompletion.GetAsync(context);

    private async Task ReportAsync(
        RoutineContext context,
        string filename,
        int threads,
        IReadOnlyList<string> scriptArgs,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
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

            var result = await launcher.StartAsync(
                resolved.Value.Details.Hostname, path, scriptArgs, threads).ConfigureAwait(false);
            if (result.Succeeded)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    $"Running {path} (PID {result.Pid}).", TerminalOutputKind.System));
            }
            else
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.FailureMessage ?? $"Could not run '{path}'.", TerminalOutputKind.System));
                foreach (var diagnostic in result.Diagnostics)
                    context.PublishOutput(new TerminalOutputEntry(diagnostic.ToString(), TerminalOutputKind.System));
            }
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"run failed: {exception.Message}", TerminalOutputKind.System));
        }
    }
}
