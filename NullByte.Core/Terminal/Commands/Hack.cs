using NullByte.Core.Gameplay.ServerActions;
using GameplayHackCommand = NullByte.Core.Gameplay.ServerActions.HackCommand;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Hack : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("hack", "Start a timed hack operation on the current server.", "hack", RequiredCapabilityId: "server.operations");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: hack", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("hack", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new GameplayHackCommand(), RoutineContext.TerminalActor), outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry("Initiating hack against the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        RoutineContext context,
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
