using NullByte.Core.Gameplay;
using GameplayHackCommand = NullByte.Core.Gameplay.HackCommand;
using NullByte.Core.Lifecycle;

using NullByte.Core.Terminal;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Help(CommandRegistry registry) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("help", "Show the available terminal commands.", "help");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: help", TerminalOutputKind.System));

        var output = new List<TerminalOutputEntry>
        {
            new("Available commands:", TerminalOutputKind.Narrative)
        };

        foreach (var command in registry.Commands)
        {
            var aliases = command.Descriptor.Aliases?.Count > 0 ? " (Aliases: " + string.Join(", ", command.Descriptor.Aliases) + ")" : "";
            output.Add(new TerminalOutputEntry(
                $"  {command.Descriptor.Usage,-18} {command.Descriptor.Description} {aliases}"));
        }

        return new TerminalResult(false, output);
    }
}

internal sealed class Exit(IApplicationLifetime applicationLifetime) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("exit", "Exits the game.", "exit", ["quit", "bye"]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count > 0)
        {
            return TerminalResult.Continue(
                new TerminalOutputEntry($"Usage: {Descriptor.Usage}", TerminalOutputKind.System));
        }

        applicationLifetime.RequestShutdown();

        return TerminalResult.Continue(
            new TerminalOutputEntry("Shutting down...", TerminalOutputKind.System));
    }
}


internal sealed class Clear : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("clear", "Clear the terminal output.", "clear", ["cls"]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments) =>
        arguments.Count == 0
            ? TerminalResult.Clear()
            : TerminalResult.Continue(new TerminalOutputEntry("Usage: clear", TerminalOutputKind.System));
}

internal sealed class Status : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("status", "Show player and runtime status.", "status");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: status", TerminalOutputKind.System));

        var game = context.Game;
        var view = game.Current;
        var elapsed = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
        List<TerminalOutputEntry> output =
        [
            new($"Player funds: ${view.PlayerMoney:N0}"),
            new($"Discovered servers: {view.DiscoveredServerIds.Length}"),
            new("Skills:"),
            .. Enum.GetValues<NullByte.Domain.Players.SkillKind>().Select(kind =>
                new TerminalOutputEntry($"  {kind}: {view.SkillLevels.GetValueOrDefault(kind.ToString(), 1)} (XP: {view.SkillExperience.GetValueOrDefault(kind.ToString()):N0})")),
            new($"Game time: {elapsed}"),
            new($"Game speed: {game.Clock.SpeedMultiplier:0.##}x"),
            new($"Active operations: {view.Operations.Length}")
        ];

        foreach (var operation in view.Operations)
        {
            var progress = operation.Elapsed.TotalSeconds / operation.Duration.TotalSeconds * 100;
            output.Add(new TerminalOutputEntry($"  {operation.Type} {operation.Target}: {progress:0}%"));
        }

        return new TerminalResult(false, output);
    }
}

internal sealed class Hack : ICommand, ICommandCompleter
{
    private readonly ServerHostnameCompleter completer = new();

    public CommandDescriptor Descriptor { get; } =
        new("hack", "Start a timed hack operation.", "hack <hostname>",
            Arguments: [new("hostname", "Target server hostname.", true)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: hack <hostname>", TerminalOutputKind.System));

        var hostname = arguments[0];
        context.SetActiveOperation(new TerminalOperationProgress("hack", hostname, 0));
        _ = ReportCompletionAsync(context, hostname,
            context.Game.SubmitAsync(new GameplayHackCommand(hostname), CommandContext.TerminalActor));

        return TerminalResult.Continue(
            new TerminalOutputEntry($"Initiating hack against {hostname}...", TerminalOutputKind.Narrative));
    }

    public IReadOnlyList<CommandSuggestion> GetCompletions(CompletionContext context) =>
        completer.GetCompletions(context);

    private static async Task ReportCompletionAsync(
        CommandContext context,
        string hostname,
        Task<CommandResult<HackResult>> operation)
    {
        try
        {
            var result = await operation.ConfigureAwait(false);
            if (!result.IsSuccess || result.Value is null)
            {
                context.SetActiveOperation(null);
                context.PublishOutput(new TerminalOutputEntry(
                    result.Code == CommandResultCodes.OperationCanceled
                        ? $"Hack against {hostname} canceled."
                        : result.Message ?? $"Hack against {hostname} failed ({result.Code}).",
                    TerminalOutputKind.System));
                return;
            }

            context.SetActiveOperation(null);
            var outcome = result.Value;
            context.PublishOutput(outcome.Succeeded
                ? new TerminalOutputEntry(
                    $"Hack against {hostname} succeeded. ${outcome.MoneyTransferred:N0} transferred.",
                    TerminalOutputKind.Narrative)
                : new TerminalOutputEntry(
                    $"Hack against {hostname} completed unsuccessfully. No money transferred.",
                    TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.SetActiveOperation(null);
            context.PublishOutput(new TerminalOutputEntry(
                $"Hack against {hostname} could not be completed: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}

internal sealed class Cancel : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("cancel", "Cancel operations owned by this terminal.", "cancel");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: cancel", TerminalOutputKind.System));

        _ = ReportCancellationAsync(context);
        return TerminalResult.Continue(
            new TerminalOutputEntry("Cancellation requested for terminal-owned operations.", TerminalOutputKind.System));
    }

    private static async Task ReportCancellationAsync(CommandContext context)
    {
        try
        {
            var result = await context.Game.SubmitAsync(
                new CancelOwnedOperationsCommand(), CommandContext.TerminalActor).ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess
                    ? $"Canceled {result.Value} terminal-owned operation(s)."
                    : result.Message ?? "Could not cancel terminal operations.",
                TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not cancel terminal operations: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
