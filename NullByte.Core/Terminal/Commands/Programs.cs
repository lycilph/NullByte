using NullByte.Core.Gameplay;
using NullByte.Domain.Networking;

namespace NullByte.Core.Terminal.Commands;

internal sealed class OpenPortTerminalCommand(string name, string description, ServerPort port) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new(name, description, $"{name} <hostname>", Arguments: [new("hostname", "Discovered target server hostname.", true)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return TerminalResult.Continue(new TerminalOutputEntry($"Usage: {name} <hostname>", TerminalOutputKind.System));
        _ = ReportAsync(context, arguments[0], context.Game.SubmitAsync(
            new OpenServerPortCommand(arguments[0], port), CommandContext.TerminalActor));
        return TerminalResult.Continue(new TerminalOutputEntry($"Attempting to open {port} on {arguments[0]}...", TerminalOutputKind.Narrative));
    }

    private static async Task ReportAsync(CommandContext context, string hostname, Task<NullByte.Core.GameRuntime.Commands.CommandResult<PortOpeningResult>> operation)
    {
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess
                    ? $"Opened {result.Value!.Port} on {result.Value.Hostname} ({result.Value.OpenedPorts}/{result.Value.RequiredPorts} required ports)."
                    : result.Message ?? $"Could not open a port on {hostname}.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"Could not open a port on {hostname}: {exception.Message}", TerminalOutputKind.System));
        }
    }
}

internal sealed class Nuke : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("nuke", "Gain root access after meeting the server's requirements.", "nuke <hostname>",
            Arguments: [new("hostname", "Discovered target server hostname.", true)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: nuke <hostname>", TerminalOutputKind.System));
        _ = ReportAsync(context, arguments[0], context.Game.SubmitAsync(
            new NukeCommand(arguments[0]), CommandContext.TerminalActor));
        return TerminalResult.Continue(new TerminalOutputEntry($"Attempting to gain root access on {arguments[0]}...", TerminalOutputKind.Narrative));
    }

    private static async Task ReportAsync(CommandContext context, string hostname, Task<NullByte.Core.GameRuntime.Commands.CommandResult<NukeResult>> operation)
    {
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess ? $"Root access granted on {result.Value!.Hostname}." : result.Message ?? $"Could not gain root access on {hostname}.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"Could not gain root access on {hostname}: {exception.Message}", TerminalOutputKind.System));
        }
    }
}
