using NullByte.Domain;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Resolves the target server for a server action. An explicit hostname must
/// resolve to a discovered server; a missing hostname targets the player's
/// current server (the terminal behaviour).
/// </summary>
internal static class ServerTargetResolver
{
    public static bool TryResolve(
        GameState state,
        string? hostname,
        out Server target,
        out string rejectionCode,
        out string rejectionMessage)
    {
        target = null!;
        rejectionCode = string.Empty;
        rejectionMessage = string.Empty;

        if (string.IsNullOrWhiteSpace(hostname))
        {
            if (state.Player.CurrentServerId is not { } currentServerId)
            {
                rejectionCode = "not-connected";
                rejectionMessage = "You are not connected to a server.";
                return false;
            }

            target = state.Network.GetServer(currentServerId);
            return true;
        }

        var resolved = state.Network.FindByHostname(hostname);
        if (resolved is null)
        {
            rejectionCode = "server-not-found";
            rejectionMessage = $"Server '{hostname.Trim()}' does not exist.";
            return false;
        }

        if (!state.Player.HasDiscoveredServer(resolved.Id))
        {
            rejectionCode = "server-not-discovered";
            rejectionMessage = $"Server '{resolved.Hostname}' has not been discovered.";
            return false;
        }

        target = resolved;
        return true;
    }
}
