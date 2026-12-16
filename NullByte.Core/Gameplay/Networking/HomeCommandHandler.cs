using NullByte.Domain;

namespace NullByte.Core.Gameplay.Networking;

/// <summary>Moves the player directly to the configured home server.</summary>
public sealed class HomeCommandHandler : ICommandHandler<HomeCommand, HomeResult>
{
    public CommandResult<HomeResult> Handle(
        HomeCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (state.Player.HomeServerId is not { } homeServerId)
            return CommandResult<HomeResult>.Rejected(
                "home-server-not-configured",
                "The player does not have a home server.");

        state.Player.ReturnHome();
        var homeServer = state.Network.GetServer(homeServerId);
        return CommandResult<HomeResult>.Success(new HomeResult(homeServer.Hostname));
    }
}
