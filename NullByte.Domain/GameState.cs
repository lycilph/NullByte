using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Files;

namespace NullByte.Domain;

public sealed class GameState
{
    public GameState(Player player, Network network, DateTimeOffset createdAt, VirtualFileSystem? fileSystem = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(network);

        Player = player;
        Network = network;
        CreatedAt = createdAt;
        FileSystem = fileSystem ?? new VirtualFileSystem();
        FileSystem.Changed += OnFileSystemChanged;
    }

    public Player Player { get; }

    public Network Network { get; }

    public DateTimeOffset CreatedAt { get; }

    public VirtualFileSystem FileSystem { get; }

    private void OnFileSystemChanged(FileChange change)
    {
        if (Player.CurrentServerId != change.ServerId || Player.CurrentDirectory.Length == 0) return;
        var current = Player.CurrentDirectory;
        if (change.IsDirectory && (current == change.Path || current.StartsWith(change.Path + "/", StringComparison.Ordinal)))
            Player.ResetDirectory();
    }
}
