using NullByte.Core.Gameplay;
using NullByte.Domain.Networking;

namespace NullByte.Core.Terminal.Commands;

internal sealed class OpenPortTerminalCommand(string name, string description, ServerPort port) : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new(name, description, name, RequiredCapabilityId: GetCapabilityId(port));

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry($"Usage: {name}", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportAsync(context, context.Game.SubmitAsync(
            new OpenServerPortCommand(port.ToString()), CommandContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry($"Attempting to open {port} on the current server...", TerminalOutputKind.Narrative));
    }

    private static string GetCapabilityId(ServerPort port) => port switch
    {
        ServerPort.Ssh => "port.ssh",
        ServerPort.Ftp => "port.ftp",
        ServerPort.Smtp => "port.smtp",
        ServerPort.Http => "port.http",
        ServerPort.Sql => "port.sql",
        _ => throw new ArgumentOutOfRangeException(nameof(port))
    };

    private static async Task ReportAsync(
        CommandContext context,
        Task<NullByte.Core.GameRuntime.Commands.CommandResult<PortOpeningResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess
                    ? $"Opened {result.Value!.Port} on {result.Value.Hostname} ({result.Value.OpenedPorts}/{result.Value.RequiredPorts} required ports)."
                    : result.Message ?? "Could not open the port on the current server.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"Could not open the port on the current server: {exception.Message}", TerminalOutputKind.System));
        }
    }
}

internal sealed class Nuke : ICommand
{
    public CommandDescriptor Descriptor { get; } =
        new("nuke", "Gain root access after meeting the server's requirements.", "nuke", RequiredCapabilityId: "action.nuke");

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 0)
            return TerminalResult.Continue(new TerminalOutputEntry("Usage: nuke", TerminalOutputKind.System));

        var outputSequence = context.BeginAsyncOutput();
        _ = ReportAsync(context, context.Game.SubmitAsync(
            new NukeCommand(), CommandContext.TerminalActor), outputSequence);
        return TerminalResult.Continue(new TerminalOutputEntry("Attempting to gain root access on the current server...", TerminalOutputKind.Narrative));
    }

    private static async Task ReportAsync(
        CommandContext context,
        Task<NullByte.Core.GameRuntime.Commands.CommandResult<NukeResult>> operation,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await operation.ConfigureAwait(false);
            context.PublishOutput(new TerminalOutputEntry(
                result.IsSuccess ? $"Root access granted on {result.Value!.Hostname}." : result.Message ?? "Could not gain root access on the current server.",
                result.IsSuccess ? TerminalOutputKind.Narrative : TerminalOutputKind.System));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"Could not gain root access on the current server: {exception.Message}", TerminalOutputKind.System));
        }
    }
}
