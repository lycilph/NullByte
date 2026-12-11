using NullByte.Domain;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

public sealed class OpenServerPortCommandHandler(ProgramCatalog catalog) : ICommandHandler<OpenServerPortCommand, PortOpeningResult>
{
    public CommandResult<PortOpeningResult> Handle(OpenServerPortCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (!Enum.TryParse<ServerPort>(command.Port, ignoreCase: true, out var port) || !Enum.IsDefined(port))
            return CommandResult<PortOpeningResult>.Rejected("unknown-port", $"Unknown port '{command.Port}'. Expected one of: ssh, ftp, smtp, http, sql.");

        var offer = catalog.Offers.FirstOrDefault(x => ProgramCatalog.GetOpensPort(x.Id) == port);
        if (offer is null)
            return CommandResult<PortOpeningResult>.Rejected("unsupported-port", "No available program can open that port.");
        if (!state.Player.OwnsProgram(offer.Id))
            return CommandResult<PortOpeningResult>.Rejected("program-required", $"You need {offer.Name} to open this port.");

        if (!ServerTargetResolver.TryResolve(state, command.Hostname, out var server, out var code, out var message))
            return CommandResult<PortOpeningResult>.Rejected(code, message);

        if (!server.SupportedPorts.Contains(port))
            return CommandResult<PortOpeningResult>.Rejected("port-not-supported", $"{server.Hostname} does not expose a {port} port.");
        if (server.HasPortOpen(port))
            return CommandResult<PortOpeningResult>.Rejected("port-already-open", $"The {port} port is already open.");

        server.OpenPort(port);
        return CommandResult<PortOpeningResult>.Success(new PortOpeningResult(server.Hostname, port.ToString(), server.OpenedPorts.Count, server.RequiredPorts));
    }
}
