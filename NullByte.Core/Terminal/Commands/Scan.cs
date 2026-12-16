using NullByte.Core.Gameplay.Networking;
using GameplayScanCommand = NullByte.Core.Gameplay.Networking.ScanCommand;

namespace NullByte.Core.Terminal.Commands;

internal sealed class Scan : IRoutine
{
    public RoutineDescriptor Descriptor { get; } =
        new("scan", "Discover servers directly connected to the current server.", "scan", RequiredCapabilityId: "network.scan");

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(
                new TerminalOutputEntry("Usage: scan", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportScanAsync(
            context,
            context.Game.SubmitAsync(new GameplayScanCommand(), RoutineContext.TerminalActor),
            outputSequence);

        return TerminalResult.Continue(
            new TerminalOutputEntry("Scanning connected servers...", TerminalOutputKind.System));
    }

    private static async Task ReportScanAsync(
        RoutineContext context,
        Task<CommandResult<ScanResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(
                    result.Message ?? "The network scan failed.",
                    TerminalOutputKind.System));
                return;
            }

            context.PublishOutput(new TerminalOutputEntry(
                $"Scanning from {result.Value.SourceHostname}...",
                TerminalOutputKind.System));

            if (result.Value.ConnectedHostnames.Count == 0)
            {
                context.PublishOutput(new TerminalOutputEntry("No connected servers found."));
                return;
            }

            foreach (var hostname in result.Value.ConnectedHostnames)
                context.PublishOutput(new TerminalOutputEntry($"  {hostname}"));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry(
                $"The network scan failed: {exception.Message}",
                TerminalOutputKind.System));
        }
    }
}
