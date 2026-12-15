using NullByte.Core.Gameplay.ServerActions;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Grow : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("grow", "Start a timed grow operation on the current server.", "grow", RequiredCapabilityId: "server.operations");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: grow", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("grow", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new GrowCommand(), RoutineContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry(
            "Initiating grow against the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        RoutineContext context,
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
