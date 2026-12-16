using NullByte.Core.Gameplay.Networking;
using GameplayHomeCommand = NullByte.Core.Gameplay.Networking.HomeCommand;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Home : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("home", "Return to the home server.", "home", RequiredCapabilityId: "network.connect");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: home", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportHomeAsync(
            context,
            context.Game.SubmitAsync(new GameplayHomeCommand(), RoutineContext.TerminalActor),
            outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry("Returning home...", TerminalOutputKind.System));
    }

    private static async Task ReportHomeAsync(
        RoutineContext context,
        Task<CommandResult<HomeResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess && result.Value is not null
                    ? $"Returned to {result.Value.Hostname}."
                    : result.Message ?? "Could not return home.",
                result.IsSuccess ? TerminalOutputKind.System : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"Could not return home: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
