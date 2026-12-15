using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Domain;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay.ServerActions;

public sealed class OpenServerPortCommandHandler(ProgramCatalog catalog) : ICommandHandler<OpenServerPortCommand, PortOpeningResult>
{
    private readonly CapabilityAvailability capabilities = new(catalog);
    public CommandResult<PortOpeningResult> Handle(OpenServerPortCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (!TryParsePort(command.Port, out var port))
            return CommandResult<PortOpeningResult>.Rejected("unknown-port", $"Unknown port '{command.Port}'. Expected one of: ssh, ftp, smtp, http, sql.");

        var offer = catalog.Offers.FirstOrDefault(x => ProgramCatalog.GetOpensPort(x.Id) == port);
        if (offer is null)
            return CommandResult<PortOpeningResult>.Rejected("unsupported-port", "No available program can open that port.");
        if (!offer.GrantedCapabilityIds.Any(capabilityId => capabilities.IsAvailable(state, capabilityId)))
            return CommandResult<PortOpeningResult>.Rejected("capability-required", $"The capability required to open {port} is not available.");

        if (!ServerTargetResolver.TryResolve(state, command.Hostname, out var server, out var code, out var message))
            return CommandResult<PortOpeningResult>.Rejected(code, message);

        if (!server.SupportedPorts.Contains(port))
            return CommandResult<PortOpeningResult>.Rejected("port-not-supported", $"{server.Hostname} does not expose a {port} port.");
        if (server.HasPortOpen(port))
            return CommandResult<PortOpeningResult>.Rejected("port-already-open", $"The {port} port is already open.");

        server.OpenPort(port);
        return CommandResult<PortOpeningResult>.Success(new PortOpeningResult(server.Hostname, port.ToString(), server.OpenedPorts.Count, server.RequiredPorts));
    }

    // Explicit whitelist: Enum.TryParse would also accept numeric ("1") and
    // composite ("ssh, ftp") strings and silently open a different port.
    private static bool TryParsePort(string? name, out ServerPort port)
    {
        port = default;
        if (string.IsNullOrWhiteSpace(name))
            return false;

        switch (name.Trim().ToLowerInvariant())
        {
            case "ssh": port = ServerPort.Ssh; return true;
            case "ftp": port = ServerPort.Ftp; return true;
            case "smtp": port = ServerPort.Smtp; return true;
            case "http": port = ServerPort.Http; return true;
            case "sql": port = ServerPort.Sql; return true;
            default: return false;
        }
    }
}
