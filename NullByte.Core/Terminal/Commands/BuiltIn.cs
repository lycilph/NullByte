using NullByte.Core.Gameplay;
using NullByte.Core.Lifecycle;
using GameplayHackCommand = NullByte.Core.Gameplay.HackCommand;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Help(CommandRegistry registry) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("help", "Show the available terminal commands.", "help", RequiredCapabilityId: "host.controls");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: help", TerminalOutputKind.System));

        var commands = registry.Commands;
        var usageWidth = commands.Max(command => command.Descriptor.Usage.Length);
        var output = new List<TerminalOutputEntry>
        {
            new("Available commands:", TerminalOutputKind.System)
        };

        foreach (var command in commands)
        {
            var aliases = command.Descriptor.Aliases?.Count > 0
                ? $" [{string.Join(", ", command.Descriptor.Aliases)}]"
                : string.Empty;
            output.Add(new TerminalOutputEntry(
                $"  {command.Descriptor.Usage.PadRight(usageWidth)} {command.Descriptor.Description}{aliases}"));
        }

        return new TerminalResult(false, output);
    }
}

internal sealed class Exit(IApplicationLifetime applicationLifetime) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("exit", "Exits the game.", "exit", ["quit", "bye"], RequiredCapabilityId: "host.controls");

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
        new("clear", "Clear the terminal output.", "clear", ["cls"], RequiredCapabilityId: "host.controls");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments) =>
        arguments.Count == 0
            ? TerminalResult.Clear()
            : TerminalResult.Continue(new TerminalOutputEntry("Usage: clear", TerminalOutputKind.System));
}

internal sealed class Status : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("status", "Show player and runtime status.", "status", RequiredCapabilityId: "player.inspect");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: status", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportStatusInspectionAsync(context, outputSequence);

        var game = context.Game;
        var view = game.Current;
        var elapsed = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
        List<TerminalOutputEntry> output =
        [
            new($"Player funds: ${view.PlayerMoney:N0}"),
            new($"Discovered servers: {view.DiscoveredServerCount}"),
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

    private static async Task ReportStatusInspectionAsync(CommandContext context, IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            _ = await context.Game.SubmitAsync(
                new StatusInspectedCommand(),
                CommandContext.TerminalActor).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not record status inspection: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}

internal sealed class Hack : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("hack", "Start a timed hack operation on the current server.", "hack", RequiredCapabilityId: "server.operations");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: hack", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("hack", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new GameplayHackCommand(), CommandContext.TerminalActor), outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry("Initiating hack against the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        CommandContext context,
        Task<CommandResult<HackResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.SetActiveOperation(null);
            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.Code == CommandResultCodes.OperationCanceled
                        ? "Hack against the current server canceled."
                        : result.Message ?? $"Hack against the current server failed ({result.Code}).",
                    TerminalOutputKind.System));
                return;
            }

            var outcome = result.Value;
            context.PublishOutput(outcome.Succeeded
                ? new TerminalOutputEntry(
                    $"Hack against {outcome.TargetHostname} succeeded. ${outcome.MoneyTransferred:N0} transferred.",
                    TerminalOutputKind.System)
                : new TerminalOutputEntry(
                    $"Hack against {outcome.TargetHostname} completed unsuccessfully. No money transferred.",
                    TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.SetActiveOperation(null);
            context.PublishOutput(new TerminalOutputEntry(
                $"Hack against the current server could not be completed: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}


internal sealed class Grow : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("grow", "Start a timed grow operation on the current server.", "grow", RequiredCapabilityId: "server.operations");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: grow", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("grow", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new GrowCommand(), CommandContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry(
            "Initiating grow against the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        CommandContext context,
        Task<CommandResult<GrowResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.SetActiveOperation(null);
            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.Code == CommandResultCodes.OperationCanceled ? "Grow operation canceled." :
                    result.Message ?? $"Grow operation failed ({result.Code}).", TerminalOutputKind.System));
                return;
            }

            context.PublishOutput(new TerminalOutputEntry(
                $"Grow against {result.Value.TargetHostname} completed. ${result.Value.MoneyGrown:N0} added.",
                TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.SetActiveOperation(null);
            context.PublishOutput(new TerminalOutputEntry($"Grow operation failed: {exception.Message}", TerminalOutputKind.System));
        }
    }
}

internal sealed class Weaken : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("weaken", "Start a timed weaken operation on the current server.", "weaken", RequiredCapabilityId: "server.operations");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: weaken", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("weaken", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new WeakenCommand(), CommandContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry(
            "Initiating weaken against the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        CommandContext context,
        Task<CommandResult<WeakenResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.SetActiveOperation(null);
            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.Code == CommandResultCodes.OperationCanceled ? "Weaken operation canceled." :
                    result.Message ?? $"Weaken operation failed ({result.Code}).", TerminalOutputKind.System));
                return;
            }

            context.PublishOutput(new TerminalOutputEntry(
                $"Weaken against {result.Value.TargetHostname} completed. Security reduced by {result.Value.SecurityReduced:F3}.",
                TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.SetActiveOperation(null);
            context.PublishOutput(new TerminalOutputEntry($"Weaken operation failed: {exception.Message}", TerminalOutputKind.System));
        }
    }
}

internal sealed class Backdoor : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("backdoor", "Install a backdoor on the current server for direct access.", "backdoor", RequiredCapabilityId: "server.backdoor");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: backdoor", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("backdoor", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new BackdoorCommand(), CommandContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry(
            "Initiating backdoor installation on the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        CommandContext context,
        Task<CommandResult<BackdoorResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.SetActiveOperation(null);
            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.Code == CommandResultCodes.OperationCanceled ? "Backdoor installation canceled." :
                    result.Message ?? $"Backdoor installation failed ({result.Code}).", TerminalOutputKind.System));
                return;
            }

            context.PublishOutput(new TerminalOutputEntry(
                $"Backdoor installed on {result.Value.TargetHostname}. You can now connect to it directly from anywhere.",
                TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.SetActiveOperation(null);
            context.PublishOutput(new TerminalOutputEntry($"Backdoor installation failed: {exception.Message}", TerminalOutputKind.System));
        }
    }
}

internal sealed class Cancel : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("cancel", "Cancel operations owned by this terminal.", "cancel", RequiredCapabilityId: "server.operations");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: cancel", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCancellationAsync(context, outputSequence);
        return TerminalResult.Continue(
            new TerminalOutputEntry("Cancellation requested for terminal-owned operations.", TerminalOutputKind.System));
    }

    private static async Task ReportCancellationAsync(CommandContext context, IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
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
