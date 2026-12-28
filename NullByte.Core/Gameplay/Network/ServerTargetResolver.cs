using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Network;

/// <summary>
/// Resolves an optional hostname target for server actions and file operations.
/// A null hostname targets the player's current server; an explicit hostname is
/// trimmed and resolved case-insensitively to a discovered server.
/// </summary>
internal static class ServerTargetResolver
{
    public static bool TryResolve(
        IGameContext context,
        string? hostname,
        out ServerState target,
        out string rejectionCode,
        out string rejectionMessage)
    {
        rejectionCode = string.Empty;
        rejectionMessage = string.Empty;

        if (hostname is null)
        {
            target = context.Network.Get(context.Player.CurrentServerId);
            if (!context.Player.HasDiscovered(target.Id))
            {
                target = null!;
                rejectionCode = "server-not-discovered";
                rejectionMessage = $"Server '{context.Network.Get(context.Player.CurrentServerId).Hostname}' has not been discovered.";
                return false;
            }

            return true;
        }

        if (string.IsNullOrWhiteSpace(hostname))
        {
            target = null!;
            rejectionCode = "server-not-found";
            rejectionMessage = "A server hostname is required.";
            return false;
        }

        var resolved = context.Network.Find(hostname);
        if (resolved is null)
        {
            target = null!;
            rejectionCode = "server-not-found";
            rejectionMessage = $"Server '{hostname.Trim()}' does not exist.";
            return false;
        }

        if (!context.Player.HasDiscovered(resolved.Id))
        {
            target = null!;
            rejectionCode = "server-not-discovered";
            rejectionMessage = $"Server '{resolved.Hostname}' has not been discovered.";
            return false;
        }

        target = resolved;
        return true;
    }

    public static bool TryResolveById(
        IGameContext context,
        ServerId serverId,
        out ServerState target,
        out string rejectionCode,
        out string rejectionMessage)
    {
        rejectionCode = string.Empty;
        rejectionMessage = string.Empty;

        var resolved = serverId.IsValid ? context.Network.Find(serverId) : null;
        if (resolved is null)
        {
            target = null!;
            rejectionCode = "server-not-found";
            rejectionMessage = "The server does not exist.";
            return false;
        }

        if (!context.Player.HasDiscovered(resolved.Id))
        {
            target = null!;
            rejectionCode = "server-not-discovered";
            rejectionMessage = $"Server '{resolved.Hostname}' has not been discovered.";
            return false;
        }

        target = resolved;
        return true;
    }
}
