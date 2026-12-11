using NullByte.Domain;

namespace NullByte.Core.Gameplay;

public sealed class OpenServerPortCommandHandler(ProgramCatalog catalog) : ICommandHandler<OpenServerPortCommand, PortOpeningResult>
{
    public CommandResult<PortOpeningResult> Handle(OpenServerPortCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        var offer = catalog.Offers.FirstOrDefault(x => ProgramCatalog.GetOpensPort(x.Id) == command.Port);
        if (offer is null)
            return CommandResult<PortOpeningResult>.Rejected("unsupported-port", "No available program can open that port.");
        if (!state.Player.OwnsProgram(offer.Id))
            return CommandResult<PortOpeningResult>.Rejected("program-required", $"You need {offer.Name} to open this port.");
        if (state.Player.CurrentServerId is not { } currentServerId)
            return CommandResult<PortOpeningResult>.Rejected("not-connected", "You are not connected to a server.");

        var server = state.Network.GetServer(currentServerId);
        if (!state.Player.HasDiscoveredServer(server.Id))
            return CommandResult<PortOpeningResult>.Rejected("server-not-discovered", "You must discover the server before opening its ports.");
        if (!server.SupportedPorts.Contains(command.Port))
            return CommandResult<PortOpeningResult>.Rejected("port-not-supported", $"{server.Hostname} does not expose a {command.Port} port.");
        if (server.HasPortOpen(command.Port))
            return CommandResult<PortOpeningResult>.Rejected("port-already-open", $"The {command.Port} port is already open.");

        server.OpenPort(command.Port);
        return CommandResult<PortOpeningResult>.Success(new PortOpeningResult(server.Hostname, command.Port, server.OpenedPorts.Count, server.RequiredPorts));
    }
}
