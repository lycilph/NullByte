using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Progression;
using NullByte.Scripting;
using System.Globalization;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Text;

namespace NullByte.Presentation.Terminal;

/// <summary>
/// WPF-free parser/dispatcher mapping terminal text to typed Core commands and queries.
/// It reads only immutable views/queries and formats results and asynchronous gameplay events.
/// </summary>
public sealed class CommandTerminal
{
    private readonly IGame game;
    private readonly ScriptHost scripts;
    private readonly Subject<TerminalEntry> scriptNotifications = new();
    private long nextScriptId;

    public CommandTerminal(IGame game, ScriptHost scripts)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
    }

    public IObservable<TerminalEntry> Notifications => game.Events
        .Select(CreateNotification)
        .Where(entry => entry is not null)
        .Select(entry => entry!)
        .Merge(scriptNotifications);

    public async Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(
        string input,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input))
            return [];

        List<string> arguments;
        try
        {
            arguments = Tokenize(input);
        }
        catch (FormatException exception)
        {
            return [Error(exception.Message)];
        }

        if (arguments.Count == 0)
            return [];

        var command = arguments[0].ToLowerInvariant();
        return command switch
        {
            "help" => Help(),
            "status" => await StatusAsync(cancellationToken),
            "scan" => await ScanAsync(cancellationToken),
            "connect" => await ConnectAsync(arguments, cancellationToken),
            "home" => await HomeAsync(cancellationToken),
            "hack" => await HackAsync(arguments, cancellationToken),
            "cancel" => await CancelAsync(arguments, cancellationToken),
            "ops" => Ops(),
            "ls" => await ListAsync(arguments, cancellationToken),
            "cd" => await ChangeDirectoryAsync(arguments, cancellationToken),
            "pwd" => Pwd(),
            "cat" => await ReadFileAsync(arguments, cancellationToken),
            "mkdir" => await MakeDirectoryAsync(arguments, cancellationToken),
            "rm" => await DeleteAsync(arguments, cancellationToken),
            "write" => await WriteFileAsync(arguments, cancellationToken),
            "run" => await RunScriptAsync(arguments, cancellationToken),
            "journal" => await JournalAsync(arguments, cancellationToken),
            "speed" => await SetSpeedAsync(arguments, cancellationToken),
            "pause" => await SetPausedAsync(true, cancellationToken),
            "resume" => await SetPausedAsync(false, cancellationToken),
            _ => [Error($"Unknown command '{arguments[0]}'. Type 'help' for available commands.")]
        };
    }

    private static TerminalEntry? CreateNotification(GameEvent gameEvent) => gameEvent switch
    {
        SkillLevelGained skill => new TerminalEntry(
            $"Hacking level increased to {skill.NewLevel}.",
            TerminalEntryKind.System),
        NarrativeEntryAdded narrative => new TerminalEntry(
            $"Narrative: {narrative.Text}",
            TerminalEntryKind.System),
        _ => null
    };

    private static TerminalEntry FormatHackCompletion(HackCompleted hack) => hack.Succeeded
        ? new TerminalEntry(
            $"Hack complete on {hack.TargetHostname}: stole ${hack.MoneyStolen.ToString("N2", CultureInfo.InvariantCulture)}, " +
            $"security {hack.SecurityAfter.ToString("0.00", CultureInfo.InvariantCulture)}, " +
            $"+{hack.ExperienceGained.ToString("0.0", CultureInfo.InvariantCulture)} XP.",
            TerminalEntryKind.Output)
        : new TerminalEntry(
            $"Hack failed on {hack.TargetHostname}: " +
            $"security {hack.SecurityAfter.ToString("0.00", CultureInfo.InvariantCulture)}, " +
            $"+{hack.ExperienceGained.ToString("0.0", CultureInfo.InvariantCulture)} XP.",
            TerminalEntryKind.System);

    private static bool IsOperationEvent(GameEvent gameEvent, long operationId) => gameEvent switch
    {
        HackCompleted hack => hack.OperationId == operationId,
        OperationCanceled canceled => canceled.OperationId == operationId,
        _ => false
    };

    private static List<string> Tokenize(string input)
    {
        var arguments = new List<string>();
        var current = new StringBuilder();
        var inToken = false;
        char? quote = null;

        foreach (var character in input)
        {
            if (quote is not null)
            {
                if (character == quote)
                    quote = null;
                else
                    current.Append(character);
                continue;
            }

            if (character is '"' or '\'')
            {
                quote = character;
                inToken = true;
                continue;
            }

            if (char.IsWhiteSpace(character))
            {
                if (inToken)
                {
                    arguments.Add(current.ToString());
                    current.Clear();
                    inToken = false;
                }

                continue;
            }

            current.Append(character);
            inToken = true;
        }

        if (quote is not null)
            throw new FormatException("Unterminated quote.");

        if (inToken)
            arguments.Add(current.ToString());

        return arguments;
    }

    private static IReadOnlyList<TerminalEntry> Help() =>
    [
        new("Available commands:", TerminalEntryKind.System),
        new("  help                 Show this help", TerminalEntryKind.Output),
        new("  status               Show player, location and operation summary", TerminalEntryKind.Output),
        new("  scan                 Discover servers connected to the current server", TerminalEntryKind.Output),
        new("  connect <server>     Connect to a discovered adjacent server", TerminalEntryKind.Output),
        new("  home                 Return to the home server", TerminalEntryKind.Output),
        new("  hack [threads]       Start a timed hack against the current server", TerminalEntryKind.Output),
        new("  cancel [id]          Cancel one owned operation, or all when no id is given", TerminalEntryKind.Output),
        new("  ops                  List active operations", TerminalEntryKind.Output),
        new("  ls [path]            List a directory", TerminalEntryKind.Output),
        new("  cd [path]            Change the working directory", TerminalEntryKind.Output),
        new("  pwd                  Print the working directory", TerminalEntryKind.Output),
        new("  cat <path>           Print a file", TerminalEntryKind.Output),
        new("  mkdir <path>         Create a directory", TerminalEntryKind.Output),
        new("  rm [-r] <path>       Delete a file or directory", TerminalEntryKind.Output),
        new("  write <path> [text]  Create or replace a file", TerminalEntryKind.Output),
        new("  run <path>           Run a C# script from the current server", TerminalEntryKind.Output),
        new("  journal              Show narrative entries and mark them seen", TerminalEntryKind.Output),
        new("  speed <multiplier>   Set simulation speed (0.1 to 100)", TerminalEntryKind.Output),
        new("  pause / resume       Pause or resume the simulation", TerminalEntryKind.Output)
    ];

    private async Task<IReadOnlyList<TerminalEntry>> StatusAsync(CancellationToken cancellationToken)
    {
        var profile = await game.QueryAsync(new GetPlayerProfileQuery(), cancellationToken);
        var operations = game.Current.Operations.Active;

        return
        [
            new($"Money: ${profile.Money.ToString("N2", CultureInfo.InvariantCulture)}", TerminalEntryKind.Output),
            new($"Hacking: level {profile.HackingLevel} ({profile.HackingExperience.ToString("0.0", CultureInfo.InvariantCulture)} XP)", TerminalEntryKind.Output),
            new($"Location: {FormatLocation(profile.CurrentServer, profile.CurrentDirectory)}", TerminalEntryKind.Output),
            new($"Discovered servers: {profile.DiscoveredServers.Length}", TerminalEntryKind.Output),
            new($"Active operations: {operations.Length}", TerminalEntryKind.Output)
        ];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ScanAsync(CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(new ScanCommand(), Actor.Terminal, cancellationToken);
        if (!result.IsSuccess)
            return [Error(result.Message ?? "Scan failed.")];

        var scan = result.Value!;
        var neighbors = scan.Neighbors.IsDefaultOrEmpty ? "none" : string.Join(", ", scan.Neighbors);
        var entries = new List<TerminalEntry>
        {
            new($"Neighbors of {scan.CurrentServer}: {neighbors}", TerminalEntryKind.Output)
        };
        if (!scan.NewlyDiscovered.IsDefaultOrEmpty)
            entries.Add(new($"Newly discovered: {string.Join(", ", scan.NewlyDiscovered)}", TerminalEntryKind.System));
        else
            entries.Add(new("No new servers discovered.", TerminalEntryKind.System));
        return entries;
    }

    private async Task<IReadOnlyList<TerminalEntry>> ConnectAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [Error("Usage: connect <server>")];

        var result = await game.SendAsync(new ConnectCommand(arguments[1]), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Connected to {result.Value}.", TerminalEntryKind.Output)]
            : [Error(result.Message ?? "Connection failed.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> HomeAsync(CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(new HomeCommand(), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Returned to {result.Value}.", TerminalEntryKind.Output)]
            : [Error(result.Message ?? "Unable to return home.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> HackAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [Error("Usage: hack [threads]")];

        var threads = 1;
        if (arguments.Count == 2 &&
            !int.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out threads))
        {
            return [Error("Threads must be an integer.")];
        }

        cancellationToken.ThrowIfCancellationRequested();

        // Subscribe before dispatching so a completion or cancellation cannot be missed.
        var gate = new object();
        var bufferedEvents = new List<GameEvent>();
        long? operationId = null;
        var resolution = new TaskCompletionSource<GameEvent>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var subscription = game.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is not (HackCompleted or OperationCanceled))
                return;

            lock (gate)
            {
                if (operationId is null)
                    bufferedEvents.Add(gameEvent);
                else if (IsOperationEvent(gameEvent, operationId.Value))
                    resolution.TrySetResult(gameEvent);
            }
        });

        var result = await game.SendAsync(new HackCommand(threads), Actor.Terminal, cancellationToken);
        if (!result.IsSuccess)
            return [Error(result.Message ?? "Hack failed to start.")];

        var started = result.Value!;
        lock (gate)
        {
            operationId = started.OperationId;
            foreach (var gameEvent in bufferedEvents)
            {
                if (IsOperationEvent(gameEvent, started.OperationId))
                {
                    resolution.TrySetResult(gameEvent);
                    break;
                }
            }

            bufferedEvents.Clear();
        }

        var resolved = await resolution.Task.WaitAsync(cancellationToken);
        return resolved switch
        {
            HackCompleted completed => [FormatHackCompletion(completed)],
            OperationCanceled canceled => [new($"Hack on {canceled.TargetHostname} canceled.", TerminalEntryKind.System)],
            _ => []
        };
    }

    private async Task<IReadOnlyList<TerminalEntry>> CancelAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count == 1)
        {
            var result = await game.SendAsync(new CancelOwnedOperationsCommand(), Actor.Terminal, cancellationToken);
            return result.IsSuccess
                ? [new($"Canceled {result.Value} operation(s).", TerminalEntryKind.Output)]
                : [Error(result.Message ?? "Unable to cancel operations.")];
        }

        if (arguments.Count != 2)
            return [Error("Usage: cancel [id]")];
        if (!long.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
            return [Error("Operation id must be an integer.")];

        var canceled = await game.SendAsync(new CancelOperationCommand(id), Actor.Terminal, cancellationToken);
        return canceled.IsSuccess
            ? [new($"Operation #{id} canceled.", TerminalEntryKind.Output)]
            : [Error(canceled.Message ?? "Unable to cancel operation.")];
    }

    private IReadOnlyList<TerminalEntry> Ops()
    {
        var operations = game.Current.Operations.Active;
        if (operations.IsDefaultOrEmpty)
            return [new("No active operations.", TerminalEntryKind.System)];

        return operations
            .Select(operation => new TerminalEntry(
                $"#{operation.Id} {operation.Type} {operation.TargetHostname} ({operation.Threads} thread(s), " +
                $"{operation.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s / " +
                $"{operation.Duration.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture)}s, " +
                $"{(operation.Progress * 100).ToString("0", CultureInfo.InvariantCulture)}%)",
                TerminalEntryKind.Output))
            .ToArray();
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [Error("Usage: ls [path]")];

        var player = game.Current.Player;
        var directory = arguments.Count == 1 ? player.CurrentDirectory : string.Empty;
        if (arguments.Count == 2 &&
            !VirtualPath.TryResolveDirectory(player.CurrentDirectory, arguments[1], out directory, out var error))
        {
            return [Error(error)];
        }

        var listing = await game.QueryAsync(new GetDirectoryListingQuery(player.CurrentServer, directory), cancellationToken);
        if (listing is null)
            return [Error($"Directory '{FormatPath(directory)}' does not exist.")];

        if (listing.Entries.IsDefaultOrEmpty)
            return [new("(empty directory)", TerminalEntryKind.System)];

        var text = string.Join("  ", listing.Entries.Select(entry => entry.IsDirectory ? entry.Name + "/" : entry.Name));
        return [new(text, TerminalEntryKind.Output)];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ChangeDirectoryAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [Error("Usage: cd [path]")];

        var path = arguments.Count == 2 ? arguments[1] : "/";
        var result = await game.SendAsync(new ChangeDirectoryCommand(path), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Directory: {FormatPath(result.Value!)}", TerminalEntryKind.Output)]
            : [Error(result.Message ?? "Unable to change directory.")];
    }

    private IReadOnlyList<TerminalEntry> Pwd()
    {
        var player = game.Current.Player;
        return [new(FormatPath(player.CurrentDirectory), TerminalEntryKind.Output)];
    }

    private async Task<IReadOnlyList<TerminalEntry>> ReadFileAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [Error("Usage: cat <path>")];

        var player = game.Current.Player;
        if (!VirtualPath.TryResolveFile(player.CurrentDirectory, arguments[1], out var path, out var error))
            return [Error(error)];

        var file = await game.QueryAsync(new GetFileContentQuery(player.CurrentServer, path), cancellationToken);
        return file is null
            ? [Error($"File '{FormatPath(path)}' does not exist.")]
            : [new(file.Content, TerminalEntryKind.Output)];
    }

    private async Task<IReadOnlyList<TerminalEntry>> MakeDirectoryAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [Error("Usage: mkdir <path>")];

        var result = await game.SendAsync(new MakeDirectoryCommand(arguments[1]), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Created directory {FormatPath(result.Value!)}.", TerminalEntryKind.Output)]
            : [Error(result.Message ?? "Unable to create directory.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> DeleteAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        var recursive = false;
        var paths = new List<string>();
        foreach (var argument in arguments.Skip(1))
        {
            if (argument is "-r" or "--recursive")
                recursive = true;
            else if (argument.StartsWith('-'))
                return [Error($"Unknown option '{argument}'.")];
            else
                paths.Add(argument);
        }

        if (paths.Count != 1)
            return [Error("Usage: rm [-r] <path>")];

        var result = await game.SendAsync(new DeletePathCommand(paths[0], recursive), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Deleted {FormatPath(result.Value!)}.", TerminalEntryKind.Output)]
            : [Error(result.Message ?? "Unable to delete path.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> WriteFileAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count < 2)
            return [Error("Usage: write <path> [text]")];

        var content = arguments.Count > 2 ? string.Join(' ', arguments.Skip(2)) : string.Empty;
        var result = await game.SendAsync(new WriteFileCommand(arguments[1], content), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Wrote {FormatPath(result.Value!)}.", TerminalEntryKind.Output)]
            : [Error(result.Message ?? "Unable to write file.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> RunScriptAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [Error("Usage: run <path>")];

        var player = game.Current.Player;
        if (!VirtualPath.TryResolveFile(player.CurrentDirectory, arguments[1], out var path, out var error))
            return [Error(error)];

        var file = await game.QueryAsync(new GetFileContentQuery(player.CurrentServer, path), cancellationToken);
        if (file is null)
            return [Error($"File '{FormatPath(path)}' does not exist.")];

        var scriptId = $"script-{Interlocked.Increment(ref nextScriptId)}";

        // Scripts run in the background so the terminal stays responsive; output and diagnostics
        // arrive through Notifications. The start entry is published first to preserve ordering.
        scriptNotifications.OnNext(new TerminalEntry(
            $"Started {scriptId} from {FormatPath(path)}.",
            TerminalEntryKind.System));
        _ = RunScriptInBackgroundAsync(scriptId, file.Content, cancellationToken);
        return [];
    }

    private async Task RunScriptInBackgroundAsync(string scriptId, string source, CancellationToken cancellationToken)
    {
        try
        {
            var result = await scripts.RunAsync(
                scriptId,
                source,
                line => scriptNotifications.OnNext(new TerminalEntry(line, TerminalEntryKind.Output)),
                cancellationToken).ConfigureAwait(false);

            PublishScriptResult(scriptId, result);
        }
        catch (Exception exception)
        {
            scriptNotifications.OnNext(Error($"{scriptId}: {exception.Message}"));
        }
    }

    private void PublishScriptResult(string scriptId, ScriptRunResult result)
    {
        if (result.Diagnostics.Count > 0)
        {
            foreach (var diagnostic in result.Diagnostics)
            {
                scriptNotifications.OnNext(Error(
                    $"{scriptId}: {diagnostic.Id} at line {diagnostic.Line}, column {diagnostic.Column}: {diagnostic.Message}"));
            }

            return;
        }

        switch (result.Status)
        {
            case ScriptRunStatus.Canceled:
                scriptNotifications.OnNext(new TerminalEntry($"Script {scriptId} canceled.", TerminalEntryKind.System));
                break;
            case ScriptRunStatus.Failed:
                scriptNotifications.OnNext(Error($"Script {scriptId} failed: {result.Error ?? "unknown error"}"));
                break;
            case ScriptRunStatus.CompilationFailed:
                scriptNotifications.OnNext(Error($"{scriptId}: {result.Error ?? "Script compilation failed."}"));
                break;
        }
    }

    private async Task<IReadOnlyList<TerminalEntry>> JournalAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 1)
            return [Error("Usage: journal")];

        var entries = game.Current.Narrative.Entries;
        if (entries.IsDefaultOrEmpty)
            return [new("No narrative entries.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry>(entries.Length);
        var unseen = new List<long>();
        foreach (var entry in entries)
        {
            if (entry.Seen)
            {
                lines.Add(new(entry.Text, TerminalEntryKind.Output));
                continue;
            }

            lines.Add(new($"[new] {entry.Text}", TerminalEntryKind.Output));
            unseen.Add(entry.EntryId);
        }

        foreach (var entryId in unseen)
        {
            var result = await game.SendAsync(new MarkNarrativeSeenCommand(entryId), Actor.Terminal, cancellationToken);
            if (!result.IsSuccess)
                return [Error(result.Message ?? "Unable to mark narrative entry seen.")];
        }

        return lines;
    }

    private async Task<IReadOnlyList<TerminalEntry>> SetSpeedAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2 ||
            !double.TryParse(arguments[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var speed))
        {
            return [Error("Usage: speed <multiplier>")];
        }

        var result = await game.SendAsync(new SetSimulationSpeedCommand(speed), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Simulation speed set to {result.Value.ToString("0.##", CultureInfo.InvariantCulture)}x.", TerminalEntryKind.Output)]
            : [Error(result.Message ?? "Unable to set simulation speed.")];
    }

    private async Task<IReadOnlyList<TerminalEntry>> SetPausedAsync(bool paused, CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(new SetPausedCommand(paused), Actor.Terminal, cancellationToken);
        if (!result.IsSuccess)
            return [Error(result.Message ?? "Unable to change simulation pause state.")];

        return [new(paused ? "Simulation paused." : "Simulation resumed.", TerminalEntryKind.Output)];
    }

    private static string FormatPath(string path) => path.Length == 0 ? "/" : "/" + path;

    private static string FormatLocation(string hostname, string directory) => $"{hostname}:{FormatPath(directory)}";

    private static TerminalEntry Error(string message) => new(message, TerminalEntryKind.Error);
}
