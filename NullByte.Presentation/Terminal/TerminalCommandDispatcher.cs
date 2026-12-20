using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal.Commands;

namespace NullByte.Presentation.Terminal;

public sealed class TerminalCommandDispatcher
{
    private readonly IGame game;
    private readonly SystemCommands system;
    private readonly NetworkCommands network;
    private readonly HackingCommands hacking;
    private readonly FileCommands files;
    private readonly NarrativeCommands narrative;
    private readonly SimulationCommands simulation;
    private readonly ScriptCommands script;
    private readonly ScriptRunner scripts;
    private readonly Action? exitApplication;
    private readonly SaveCommands? saves;

    public TerminalCommandDispatcher(
        IGame game,
        ScriptRunner scripts,
        ISaveGameService? saveService = null,
        Action? exitApplication = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
        this.exitApplication = exitApplication;
        system = new(game);
        network = new(game);
        hacking = new(game);
        files = new(game);
        narrative = new(game);
        simulation = new(game);
        script = new(game, scripts);
        saves = game is IGameSession session && saveService is not null
            ? new SaveCommands(session, saveService, scripts)
            : null;
    }

    public Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var command = arguments[0].ToLowerInvariant();
        return command switch
        {
            "help" => Result(SystemCommands.Help(IsUnlocked(UnlockIds.RemoteConnect))),
            "exit" => ExitAsync(arguments),
            "status" => system.StatusAsync(cancellationToken),
            "scan" => network.ScanAsync(cancellationToken),
            "connect" when IsUnlocked(UnlockIds.RemoteConnect) => network.ConnectAsync(arguments, cancellationToken),
            "home" => network.HomeAsync(cancellationToken),
            "hack" => hacking.HackAsync(arguments, cancellationToken),
            "cancel" => hacking.CancelAsync(arguments, cancellationToken),
            "ops" => Result(hacking.Ops()),
            "ls" => files.ListAsync(arguments, cancellationToken),
            "cd" => files.ChangeDirectoryAsync(arguments, cancellationToken),
            "pwd" => Result(files.Pwd()),
            "cat" => files.ReadFileAsync(arguments, cancellationToken),
            "mkdir" => files.MakeDirectoryAsync(arguments, cancellationToken),
            "rm" => files.DeleteAsync(arguments, cancellationToken),
            "write" => files.WriteFileAsync(arguments, cancellationToken),
            "run" => script.RunAsync(arguments, cancellationToken),
            "journal" => narrative.JournalAsync(arguments, cancellationToken),
            "save" when saves is not null => saves.SaveAsync(arguments, cancellationToken),
            "load" when saves is not null => saves.LoadAsync(arguments, cancellationToken),
            "save" or "load" => Result([TerminalFormat.Error("Persistence is not configured.")]),
            "speed" => simulation.SetSpeedAsync(arguments, cancellationToken),
            "pause" => simulation.SetPausedAsync(true, cancellationToken),
            "resume" => simulation.SetPausedAsync(false, cancellationToken),
            _ => Result([TerminalFormat.Error($"Unknown command '{arguments[0]}'. Type 'help' for available commands.")])
        };
    }

    private bool IsUnlocked(string unlockId) =>
        game.Current.Progression.Unlocked.Any(id => string.Equals(id, unlockId, StringComparison.Ordinal));

    private async Task<IReadOnlyList<TerminalEntry>> ExitAsync(IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: exit")];

        await scripts.CancelAllAsync().ConfigureAwait(false);
        exitApplication?.Invoke();
        return [new("Shutting down.", TerminalEntryKind.System)];
    }

    private static Task<IReadOnlyList<TerminalEntry>> Result(IReadOnlyList<TerminalEntry> entries) =>
        Task.FromResult(entries);
}
