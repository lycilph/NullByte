using NullByte.Core.Scripting;
using NullByte.Domain.Files;

namespace NullByte.Core.Terminal.Commands;

/// <summary>Script-launching port used when no scripting host is composed.</summary>
internal sealed class NullScriptLauncher : IScriptLauncher
{
    public static readonly NullScriptLauncher Instance = new();

    public const string UnavailableMessage = "Scripting is not available in this session.";

    public event Action<ScriptProcessInfo>? ProcessStarted { add { } remove { } }
    public event Action<ScriptProcessInfo>? ProcessCompleted { add { } remove { } }
    public event Action<ScriptProcessInfo, Exception>? ProcessFailed { add { } remove { } }
    public event Action<ScriptProcessInfo>? ProcessKilled { add { } remove { } }
    public event Action<ScriptProcessInfo>? ProcessTerminated { add { } remove { } }
    public event Action<int, string>? ProcessOutput { add { } remove { } }

    public Task<ScriptStartResult> StartAsync(string hostname, string filename, IReadOnlyList<string> args, int threads, CancellationToken cancellationToken = default) =>
        Task.FromResult(ScriptStartResult.Failure(UnavailableMessage));

    public Task<ScriptRamResult> MeasureRamAsync(string hostname, string filename, CancellationToken cancellationToken = default) =>
        Task.FromResult(ScriptRamResult.Failure(UnavailableMessage));

    public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) => [];

    public bool Kill(int pid) => false;

    public int KillAll() => 0;

    public bool ScriptRunning(string filename, string hostname) => false;

    public Task<double> GetScriptRamAsync(string filename, string hostname, CancellationToken cancellationToken = default) =>
        Task.FromResult(0d);

    public double GetUsedRam(string hostname) => 0;

    public double GetUsedRam(Guid serverId) => 0;
}

internal sealed class RunScript(
    IScriptLauncher launcher,
    string name = "run",
    string usage = "run <filename> [-t <threads>] [args...]") : ICommand, ICommandCompleter
{
    public CommandDescriptor Descriptor { get; } =
        new(name, "Run a script, optionally with several threads.", usage, RequiredCapabilityId: "scripts.execute",
            Arguments: [new("filename", "Script file to run.", true), new("[args...]", "Arguments passed to the script.", false)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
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
        CommandContext context,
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

internal sealed class ScriptMemory(
    IScriptLauncher launcher,
    string usage = "mem <filename> [-t <threads>]") : ICommand, ICommandCompleter
{
    public CommandDescriptor Descriptor { get; } =
        new("mem", "Displays the amount of RAM required to run a script.", usage, RequiredCapabilityId: "scripts.inspect",
            Arguments: [new("filename", "Script file to measure.", true)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (!ScriptCommandArguments.TryParse(arguments, allowScriptArgs: false, out var filename, out var threads, out _))
            return ScriptCommandArguments.UsageResult(usage);

        _ = ReportAsync(context, filename, threads);
        return TerminalResult.Continue();
    }

    public Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context) =>
        ScriptFileCompletion.GetAsync(context);

    private async Task ReportAsync(CommandContext context, string filename, int threads)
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

internal sealed class ScriptFree(IScriptLauncher launcher) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("free", "Check the current server's memory (RAM) usage.", "free", RequiredCapabilityId: "scripts.inspect");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return ScriptCommandArguments.UsageResult("free");

        _ = ReportAsync(context);
        return TerminalResult.Continue();
    }

    private async Task ReportAsync(CommandContext context)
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

internal sealed class ScriptPs(IScriptLauncher launcher) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("ps", "Displays running scripts.", "ps", RequiredCapabilityId: "scripts.inspect");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return ScriptCommandArguments.UsageResult("ps");

        _ = ReportAsync(context);
        return TerminalResult.Continue();
    }

    private async Task ReportAsync(CommandContext context)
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

internal sealed class ScriptKill(IScriptLauncher launcher) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("kill", "Stops the specified script process.", "kill <pid>", RequiredCapabilityId: "scripts.control",
            Arguments: [new("pid", "Process id to stop.", true)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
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

internal sealed class ScriptKillAll(IScriptLauncher launcher) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("killall", "Stops all running scripts.", "killall", RequiredCapabilityId: "scripts.control");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return ScriptCommandArguments.UsageResult("killall");

        var killed = launcher.KillAll();
        return TerminalResult.Continue(new TerminalOutputEntry(
            $"Killing all processes... [{killed} processes killed]", TerminalOutputKind.System));
    }
}

internal static class ScriptCommandArguments
{
    public static TerminalResult UsageResult(string usage) =>
        TerminalResult.Continue(new TerminalOutputEntry($"Usage: {usage}", TerminalOutputKind.System));

    public static bool TryParse(
        IReadOnlyList<string> arguments,
        bool allowScriptArgs,
        out string filename,
        out int threads,
        out IReadOnlyList<string> scriptArgs)
    {
        filename = string.Empty;
        threads = 1;
        scriptArgs = [];

        if (arguments.Count == 0)
            return false;

        // A leading flag where the filename belongs is a usage error, not a path.
        if (arguments[0].StartsWith('-'))
            return false;

        filename = arguments[0];
        var index = 1;
        if (index < arguments.Count && arguments[index] == "-t")
        {
            if (index + 1 >= arguments.Count || !int.TryParse(arguments[index + 1], out threads) || threads < 1)
                return false;
            index += 2;
        }

        if (!allowScriptArgs && index < arguments.Count)
            return false;

        scriptArgs = arguments.Skip(index).ToArray();
        return true;
    }

    public static async Task<(ServerDetailsView Details, string Directory)?> ResolveCurrentAsync(CommandContext context)
    {
        var profile = await context.Queries.QueryAsync(
            new GetPlayerProfileQuery()).ConfigureAwait(false);
        if (profile.CurrentServerId is not { } currentServerId)
            return null;

        var details = await context.Queries.QueryAsync(
            new GetServerDetailsQuery(currentServerId)).ConfigureAwait(false);
        return details is null ? null : (details, profile.CurrentDirectory);
    }

    public static string? ResolveFilename(string currentDirectory, string typed, CommandContext context)
    {
        if (PathResolver.TryResolveFile(currentDirectory, typed, out var resolved, out var error))
            return resolved;

        context.PublishOutput(new TerminalOutputEntry($"Invalid file name '{typed}': {error}", TerminalOutputKind.System));
        return null;
    }
}

internal static class ScriptFileCompletion
{
    public static async Task<IReadOnlyList<CommandSuggestion>> GetAsync(CompletionContext context)
    {
        if (context.ArgumentIndex != 0)
            return [];

        var current = context.CurrentArgument;
        var profile = await context.Queries.QueryAsync(
            new GetPlayerProfileQuery(),
            context.CancellationToken).ConfigureAwait(false);
        if (profile.CurrentServerId is not { } currentServerId)
            return [];

        var slash = current.LastIndexOf('/');
        var requestedParent = slash < 0 ? "" : current[..slash];
        var leaf = slash < 0 ? current : current[(slash + 1)..];
        var basePath = current.StartsWith('/') || profile.CurrentDirectory.Length == 0
            ? requestedParent.TrimStart('/')
            : profile.CurrentDirectory + (requestedParent.Length == 0 ? "" : "/" + requestedParent);
        var replacePrefix = slash < 0 ? "" : current[..(slash + 1)];

        var listing = await context.Queries.QueryAsync(
            new GetDirectoryListingQuery(currentServerId, basePath),
            context.CancellationToken).ConfigureAwait(false);
        if (listing is null)
            return [];

        return listing.Entries
            .Where(item => !item.IsDirectory)
            .Where(item => item.Name.StartsWith(leaf, StringComparison.OrdinalIgnoreCase))
            .Select(item => new CommandSuggestion(item.Name, replacePrefix + item.Name))
            .OrderBy(item => item.DisplayText, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
