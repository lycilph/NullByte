using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Scripting;
using NullByte.Scripting.Compilation;
using System.Globalization;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class ScriptCommands
{
    private const string RunUsage = "Usage: run <filename> [-t <threads>] [args...]";
    private const string MemUsage = "Usage: mem <filename> [-t <threads>]";

    private readonly IGame game;
    private readonly ScriptRuntime scripts;

    public ScriptCommands(IGame game, ScriptRuntime scripts)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "run",
            "  run <filename> [-t <threads>] [args...]  Run a C# script from the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ScriptsExecute),
            RunAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "mem",
            "  mem <filename> [-t <threads>]  Show the RAM required to run a script",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ScriptsInspect),
            MemAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "free",
            "  free                 Show memory usage on the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ScriptsInspect),
            FreeAsync),
        new(
            "ps",
            "  ps                   List running scripts on the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ScriptsInspect),
            PsAsync),
        new(
            "kill",
            "  kill <pid>           Stop a running script process",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ScriptsControl),
            KillAsync,
            [new TerminalArgumentCompletion(components.ScriptPids)]),
        new(
            "killall",
            "  killall              Stop all running scripts",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ScriptsControl),
            KillAllAsync)
    ];

    public async Task<IReadOnlyList<TerminalEntry>> RunAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (!TryParseArguments(arguments, allowScriptArgs: true, out var filename, out var threads, out var scriptArgs))
            return [TerminalFormat.Error(RunUsage)];

        var player = game.Current.Player;
        if (string.IsNullOrWhiteSpace(player.CurrentServer))
            return [TerminalFormat.Error("You are not connected to a server.")];
        if (!VirtualPath.TryResolveFile(player.CurrentDirectory, filename, out var path, out var error))
            return [TerminalFormat.Error($"Invalid file name '{filename}': {error}")];

        var result = await scripts
            .StartAsync(player.CurrentServer, path, scriptArgs, threads, cancellationToken)
            .ConfigureAwait(false);
        if (result.Succeeded)
            return [];

        return FormatFailure(result.FailureMessage ?? $"Could not run '{path}'.", result.Diagnostics);
    }

    public async Task<IReadOnlyList<TerminalEntry>> MemAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (!TryParseArguments(arguments, allowScriptArgs: false, out var filename, out var threads, out _))
            return [TerminalFormat.Error(MemUsage)];

        var player = game.Current.Player;
        if (string.IsNullOrWhiteSpace(player.CurrentServer))
            return [TerminalFormat.Error("You are not connected to a server.")];
        if (!VirtualPath.TryResolveFile(player.CurrentDirectory, filename, out var path, out var error))
            return [TerminalFormat.Error($"Invalid file name '{filename}': {error}")];

        var measured = await scripts
            .MeasureRamAsync(player.CurrentServer, path, cancellationToken)
            .ConfigureAwait(false);
        if (!measured.Succeeded)
            return FormatFailure(measured.FailureMessage ?? $"Could not measure '{path}'.", measured.Diagnostics);

        var entries = new List<TerminalEntry>
        {
            new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"This script requires {measured.RamCost * threads:N2}GB of RAM to run for {threads} thread(s)"),
                TerminalEntryKind.Output)
        };
        foreach (var diagnostic in measured.Diagnostics)
            entries.Add(DiagnosticEntry(diagnostic));
        return entries;
    }

    public async Task<IReadOnlyList<TerminalEntry>> FreeAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: free")];

        var details = await GetCurrentServerAsync(cancellationToken).ConfigureAwait(false);
        if (details is null)
            return [TerminalFormat.Error("You are not connected to a server.")];

        var maximum = details.RamGb;
        var used = await game
            .QueryAsync(new GetServerUsedRamQuery(details.ServerId), cancellationToken)
            .ConfigureAwait(false);
        var available = Math.Max(0d, maximum - used);
        var percent = maximum > 0d ? used / maximum * 100d : 0d;
        return
        [
            new(string.Create(CultureInfo.InvariantCulture, $"Total: {maximum,11:N2}GB"), TerminalEntryKind.Output),
            new(
                string.Create(CultureInfo.InvariantCulture, $"Used: {used,12:N2}GB ({percent:N2}%)"),
                TerminalEntryKind.Output),
            new(string.Create(CultureInfo.InvariantCulture, $"Available: {available,7:N2}GB"), TerminalEntryKind.Output)
        ];
    }

    public async Task<IReadOnlyList<TerminalEntry>> PsAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: ps")];

        var details = await GetCurrentServerAsync(cancellationToken).ConfigureAwait(false);
        if (details is null)
            return [TerminalFormat.Error("You are not connected to a server.")];

        var processes = await game
            .QueryAsync(new GetScriptProcessesQuery(details.ServerId), cancellationToken)
            .ConfigureAwait(false);
        if (processes.IsDefaultOrEmpty)
            return [new($"No scripts are running on {details.Hostname}.", TerminalEntryKind.Output)];

        var width = Math.Max(24, processes.Max(process => process.Filename.Length));
        var entries = new List<TerminalEntry>
        {
            new($"Scripts running on {details.Hostname}:", TerminalEntryKind.Output),
            new($"{"Filename".PadRight(width)} {"PID",5} {"Threads",8} {"State",12} Arguments", TerminalEntryKind.Output)
        };
        foreach (var process in processes)
        {
            var scriptArguments = process.Args.IsDefaultOrEmpty ? string.Empty : string.Join(" ", process.Args);
            entries.Add(new(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{process.Filename.PadRight(width)} {process.Pid,5} {process.Threads,8} {process.State,12} {scriptArguments}"),
                TerminalEntryKind.Output));
        }

        return entries;
    }

    public async Task<IReadOnlyList<TerminalEntry>> KillAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: kill <pid>")];

        if (!int.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var pid) || pid < 0)
        {
            return
            [
                new TerminalEntry($"Not a valid pid: [{arguments[1]}]", TerminalEntryKind.System)
            ];
        }

        var killed = await scripts.KillAsync(pid, cancellationToken).ConfigureAwait(false);
        return [new TerminalEntry($"Killing process {pid}... {killed}", TerminalEntryKind.System)];
    }

    public async Task<IReadOnlyList<TerminalEntry>> KillAllAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: killall")];

        var killed = await scripts.KillAllAsync(cancellationToken).ConfigureAwait(false);
        return
        [
            new TerminalEntry($"Killing all processes... [{killed} processes killed]", TerminalEntryKind.System)
        ];
    }

    private async Task<ServerDetailsQueryResult?> GetCurrentServerAsync(CancellationToken cancellationToken)
    {
        var profile = await game
            .QueryAsync(new GetPlayerProfileQuery(), cancellationToken)
            .ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(profile.CurrentServer))
            return null;

        return await game
            .QueryAsync(new GetServerDetailsQuery(profile.CurrentServer), cancellationToken)
            .ConfigureAwait(false);
    }

    private static bool TryParseArguments(
        IReadOnlyList<string> arguments,
        bool allowScriptArgs,
        out string filename,
        out int threads,
        out IReadOnlyList<string> scriptArgs)
    {
        filename = string.Empty;
        threads = 1;
        scriptArgs = [];

        if (arguments.Count < 2)
            return false;
        if (arguments[1].StartsWith('-'))
            return false;

        filename = arguments[1];
        var index = 2;
        if (index < arguments.Count && string.Equals(arguments[index], "-t", StringComparison.Ordinal))
        {
            if (index + 1 >= arguments.Count ||
                !int.TryParse(arguments[index + 1], NumberStyles.None, CultureInfo.InvariantCulture, out threads) ||
                threads < 1)
            {
                return false;
            }

            index += 2;
        }

        if (!allowScriptArgs && index < arguments.Count)
            return false;

        scriptArgs = index < arguments.Count ? arguments.Skip(index).ToArray() : [];
        return true;
    }

    private static IReadOnlyList<TerminalEntry> FormatFailure(
        string message,
        IReadOnlyList<ScriptDiagnostic> diagnostics)
    {
        var entries = new List<TerminalEntry> { TerminalFormat.Error(message) };
        foreach (var diagnostic in diagnostics)
            entries.Add(DiagnosticEntry(diagnostic));
        return entries;
    }

    private static TerminalEntry DiagnosticEntry(ScriptDiagnostic diagnostic) =>
        TerminalFormat.Error(diagnostic.ToString());
}
