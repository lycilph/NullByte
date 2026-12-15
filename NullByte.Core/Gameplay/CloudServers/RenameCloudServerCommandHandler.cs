using NullByte.Domain;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay.CloudServers;

public sealed class RenameCloudServerCommandHandler
    : ICommandHandler<RenameCloudServerCommand, CloudServerResult>
{
    public CommandResult<CloudServerResult> Handle(
        RenameCloudServerCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        var serverId = new ServerId(command.ServerId);
        if (!state.Network.Contains(serverId))
            return CommandResult<CloudServerResult>.Rejected("cloud-server-not-found", "There is no such cloud server.");

        var server = state.Network.GetServer(serverId);
        if (!server.IsCloudServer)
            return CommandResult<CloudServerResult>.Rejected("cloud-server-not-found", "There is no such cloud server.");
        if (string.IsNullOrWhiteSpace(command.NewHostname))
            return CommandResult<CloudServerResult>.Rejected("cloud-hostname-required", "A new hostname is required.");

        var existing = state.Network.FindByHostname(command.NewHostname);
        if (existing is not null && existing.Id != server.Id)
            return CommandResult<CloudServerResult>.Rejected("cloud-hostname-duplicate", $"A server named '{command.NewHostname.Trim()}' already exists.");

        state.Network.RenameServer(server.Id, command.NewHostname);
        var ramGb = server.RamGb != Math.Truncate(server.RamGb) ? 0 : (int)server.RamGb;
        return CommandResult<CloudServerResult>.Success(new CloudServerResult(server.Id.Value, server.Hostname, ramGb, 0m));
    }
}
