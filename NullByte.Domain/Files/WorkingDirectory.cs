using NullByte.Domain.Networking;

namespace NullByte.Domain.Files;

/// <summary>Resolves and changes the player's directory on the connected server.</summary>
public sealed class WorkingDirectory(GameState state)
{
    public string Current => state.Player.CurrentDirectory;

    public bool TryResolve(string typed, out string resolved, out string error) =>
        PathResolver.TryResolve(Current, typed, out resolved, out error);

    public bool TryResolveFile(string typed, out string resolved, out string error) =>
        PathResolver.TryResolveFile(Current, typed, out resolved, out error);

    public bool TryChange(string typed, out string error)
    {
        if (!TryResolve(typed, out var path, out error)) return false;
        if (state.Player.CurrentServerId is not { } serverId)
        {
            error = "The player is not connected to a server.";
            return false;
        }
        if (!state.FileSystem.DirectoryExists(serverId, path))
        {
            error = state.FileSystem.TryReadFile(serverId, path, out _)
                ? $"{typed} is a file, not a directory."
                : $"Directory not found: {typed}";
            return false;
        }
        state.Player.ChangeDirectory(path);
        error = "";
        return true;
    }
}
