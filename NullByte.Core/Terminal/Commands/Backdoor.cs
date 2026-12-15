using NullByte.Core.Gameplay.ServerActions;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Backdoor : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("backdoor", "Install a backdoor on the current server for direct access.", "backdoor", RequiredCapabilityId: "server.backdoor");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: backdoor", TerminalOutputKind.System));

        context.SetActiveOperation(new TerminalOperationProgress("backdoor", "current server", 0));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportCompletionAsync(context,
            context.Game.SubmitAsync(new BackdoorCommand(), RoutineContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry(
            "Initiating backdoor installation on the current server...", TerminalOutputKind.System));
    }

    private static async Task ReportCompletionAsync(
        RoutineContext context,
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
