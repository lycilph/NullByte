using NullByte.Domain;
using NullByte.Domain.Facts;

namespace NullByte.Core.Gameplay.Networking;

/// <summary>Enforces discovery and adjacency before changing the player's current server.</summary>
public sealed class ConnectCommandHandler : ICommandHandler<ConnectCommand, ConnectResult>
{
    public CommandResult<ConnectResult> Handle(
        ConnectCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<ConnectResult>.Rejected(
                "invalid-target",
                "A server name is required.");

        var target = state.Network.FindByHostname(command.Hostname);
        if (target is null)
            return CommandResult<ConnectResult>.Rejected(
                "server-not-found",
                $"Unknown server: {command.Hostname}");

        if (state.Player.CurrentServerId is not { } currentServerId)
            return CommandResult<ConnectResult>.Rejected(
                "player-not-connected",
                "The player is not connected to a server.");

        if (target.Id == currentServerId)
            return CommandResult<ConnectResult>.Rejected(
                "already-connected",
                $"Already connected to {target.Hostname}.");

        if (!state.Player.HasDiscoveredServer(target.Id))
            return CommandResult<ConnectResult>.Rejected(
                "server-not-discovered",
                $"Server '{target.Hostname}' has not been discovered.");

        if (!target.HasBackdoor && !state.Network.AreConnected(currentServerId, target.Id))
            return CommandResult<ConnectResult>.Rejected(
                "server-not-adjacent",
                $"Server '{target.Hostname}' is not directly connected to the current server and has no backdoor.");

        var previousHostname = state.Network.GetServer(currentServerId).Hostname;
        state.Player.ConnectToServer(target.Id);
        context.PublishFact(new ServerConnectedFact(target.Id.Value, target.Hostname, previousHostname));
        return CommandResult<ConnectResult>.Success(new ConnectResult(target.Hostname));
    }
}
