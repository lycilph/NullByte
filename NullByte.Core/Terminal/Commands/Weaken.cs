using NullByte.Core.Gameplay.ServerActions;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Weaken : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("weaken", "Start a timed weaken operation on the current server.", "weaken", RequiredCapabilityId: "server.operations");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: weaken", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("weaken", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new WeakenCommand(), RoutineContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry(
            "Initiating weaken against the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        RoutineContext context,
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
