using NullByte.Core.Gameplay;
using NullByte.Core.Lifecycle;

namespace NullByte.Core.Terminal;

internal sealed class HelpTerminalCommand(TerminalCommandRegistry registry) : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("help", "Show the available terminal commands.", "help");

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalCommandResult.Continue(new TerminalOutputEntry("Usage: help", TerminalOutputKind.System));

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

        return new TerminalCommandResult(false, output);
    }
}

internal sealed class ExitTerminalCommand(IApplicationLifetime applicationLifetime) : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("exit", "Exits the game.", "exit", ["quit", "bye"]);

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count > 0)
        {
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry($"Usage: {Descriptor.Usage}", TerminalOutputKind.System));
        }

        applicationLifetime.RequestShutdown();

        return TerminalCommandResult.Continue(
            new TerminalOutputEntry("Shutting down...", TerminalOutputKind.System));
    }
}


internal sealed class ClearTerminalCommand : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("clear", "Clear the terminal output.", "clear", ["cls"]);

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments) =>
        arguments.Count == 0
            ? TerminalCommandResult.Clear()
            : TerminalCommandResult.Continue(new TerminalOutputEntry("Usage: clear", TerminalOutputKind.System));
}

internal sealed class StatusTerminalCommand : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("status", "Show player and runtime status.", "status");

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalCommandResult.Continue(new TerminalOutputEntry("Usage: status", TerminalOutputKind.System));

        var game = context.Game;
        var view = game.Current;
        var elapsed = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
        List<TerminalOutputEntry> output =
        [
            new($"Player funds: ${view.PlayerMoney:N0}"),
            new($"Discovered servers: {view.Servers.Length}"),
            new($"Game time: {elapsed}"),
            new($"Game speed: {game.Clock.SpeedMultiplier:0.##}x"),
            new($"Active operations: {view.Operations.Length}")
        ];

        foreach (var operation in view.Operations)
        {
            var progress = operation.Elapsed.TotalSeconds / operation.Duration.TotalSeconds * 100;
            output.Add(new TerminalOutputEntry($"  {operation.Type} {operation.Target}: {progress:0}%"));
        }

        return new TerminalCommandResult(false, output);
    }
}

internal sealed class NetworkTerminalCommand : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("network", "List discovered servers and connections.", "network");

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalCommandResult.Continue(new TerminalOutputEntry("Usage: network", TerminalOutputKind.System));

        var servers = context.Game.Current.Servers;
        var namesById = servers.ToDictionary(server => server.Id, server => server.Hostname);
        List<TerminalOutputEntry> output = [new("Discovered network:", TerminalOutputKind.Narrative)];

        foreach (var server in servers.OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase))
        {
            var connections = server.ConnectedServerIds
                .Where(namesById.ContainsKey)
                .Select(id => namesById[id])
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            output.Add(new TerminalOutputEntry(
                $"  {server.Hostname,-16} {(server.HasRootAccess ? "[root]" : "[no access]"),-12} " +
                $"money ${server.Money:N0}/${server.MaximumMoney:N0}"));
            output.Add(new TerminalOutputEntry(
                $"    connections: {(connections.Length > 0 ? string.Join(", ", connections) : "none")}"));
        }

        return new TerminalCommandResult(false, output);
    }
}

internal sealed class HackTerminalCommand : ITerminalCommand, ITerminalCommandCompleter
{
    private readonly ServerHostnameTerminalCommandCompleter completer = new();

    public TerminalCommandDescriptor Descriptor { get; } =
        new("hack", "Start a timed hack operation.", "hack <hostname>",
            Arguments: [new("hostname", "Target server hostname.", true)]);

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return TerminalCommandResult.Continue(
                new TerminalOutputEntry("Usage: hack <hostname>", TerminalOutputKind.System));

        var hostname = arguments[0];
        context.SetActiveOperation(new TerminalOperationProgress("hack", hostname, 0));
        _ = ReportCompletionAsync(context, hostname,
            context.Game.SubmitAsync(new HackCommand(hostname), TerminalCommandContext.TerminalActor));

        return TerminalCommandResult.Continue(
            new TerminalOutputEntry($"Initiating hack against {hostname}...", TerminalOutputKind.Narrative));
    }

    public IReadOnlyList<TerminalCommandSuggestion> GetCompletions(TerminalCommandCompletionContext context) =>
        completer.GetCompletions(context);

    private static async Task ReportCompletionAsync(
        TerminalCommandContext context,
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

internal sealed class CancelTerminalCommand : ITerminalCommand
{
    public TerminalCommandDescriptor Descriptor { get; } =
        new("cancel", "Cancel operations owned by this terminal.", "cancel");

    public TerminalCommandResult Execute(TerminalCommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalCommandResult.Continue(new TerminalOutputEntry("Usage: cancel", TerminalOutputKind.System));

        _ = ReportCancellationAsync(context);
        return TerminalCommandResult.Continue(
            new TerminalOutputEntry("Cancellation requested for terminal-owned operations.", TerminalOutputKind.System));
    }

    private static async Task ReportCancellationAsync(TerminalCommandContext context)
    {
        try
        {
            var result = await context.Game.SubmitAsync(
                new CancelOwnedOperationsCommand(), TerminalCommandContext.TerminalActor).ConfigureAwait(false);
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
