using NullByte.Core.Contracts;

namespace NullByte.Presentation.Terminal;

public sealed class TerminalCommandDispatcher
{
    private readonly TerminalSystemCommands system;
    private readonly TerminalNetworkCommands network;
    private readonly TerminalHackingCommands hacking;
    private readonly TerminalFileCommands files;
    private readonly TerminalNarrativeCommands narrative;
    private readonly TerminalSimulationCommands simulation;
    private readonly TerminalScriptCommands script;

    public TerminalCommandDispatcher(IGame game, ScriptRunner scripts)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        system = new(game);
        network = new(game);
        hacking = new(game);
        files = new(game);
        narrative = new(game);
        simulation = new(game);
        script = new(game, scripts);
    }

    public Task<IReadOnlyList<TerminalEntry>> ExecuteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var command = arguments[0].ToLowerInvariant();
        return command switch
        {
            "help" => Result(system.Help()),
            "status" => system.StatusAsync(cancellationToken),
            "scan" => network.ScanAsync(cancellationToken),
            "connect" => network.ConnectAsync(arguments, cancellationToken),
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
            "speed" => simulation.SetSpeedAsync(arguments, cancellationToken),
            "pause" => simulation.SetPausedAsync(true, cancellationToken),
            "resume" => simulation.SetPausedAsync(false, cancellationToken),
            _ => Result([TerminalFormat.Error($"Unknown command '{arguments[0]}'. Type 'help' for available commands.")])
        };
    }

    private static Task<IReadOnlyList<TerminalEntry>> Result(IReadOnlyList<TerminalEntry> entries) =>
        Task.FromResult(entries);
}
