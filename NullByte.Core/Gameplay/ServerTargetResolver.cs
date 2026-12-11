using NullByte.Domain;
using NullByte.Domain.Networking;

namespace NullByte.Core.Gameplay;

/// <summary>
/// Resolves the target server for a server action. A null hostname targets
/// the player's current server (the terminal behaviour); any non-null
/// hostname — including whitespace-only, which is rejected — must resolve
/// to a discovered server. Thread counts accepted from any actor are
/// bounded by <see cref="MaxThreads"/>.
/// </summary>
internal static class ServerTargetResolver
{
    public const int MaxThreads = 1024;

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

        if (hostname is null)
        {
            if (state.Player.CurrentServerId is not { } currentServerId)
            {
                rejectionCode = "not-connected";
                rejectionMessage = "You are not connected to a server.";
                return false;
            }

            target = state.Network.GetServer(currentServerId);
            if (!state.Player.HasDiscoveredServer(target.Id))
            {
                rejectionCode = "server-not-discovered";
                rejectionMessage = $"Server '{target.Hostname}' has not been discovered.";
                return false;
            }

            return true;
        }

        if (string.IsNullOrWhiteSpace(hostname))
        {
            rejectionCode = "server-not-found";
            rejectionMessage = "A server hostname is required.";
            return false;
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
