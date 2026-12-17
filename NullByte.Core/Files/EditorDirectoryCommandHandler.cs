using System.Collections.Immutable;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Files;
using NullByte.Domain.Networking;

namespace NullByte.Core.Files;

/// <summary>Executes a targeted editor directory listing on the game-state owner thread.</summary>
public sealed class EditorDirectoryCommandHandler : ICommandHandler<EditorDirectoryCommand, DirectoryListingView>
{
    public CommandResult<DirectoryListingView> Handle(
        EditorDirectoryCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (command.TargetServerId == Guid.Empty)
            return CommandResult<DirectoryListingView>.Rejected("server-not-found", "The server does not exist.");

        var serverId = new ServerId(command.TargetServerId);
        if (!state.Network.Contains(serverId))
            return CommandResult<DirectoryListingView>.Rejected("server-not-found", "The server does not exist.");
        if (!state.Player.HasDiscoveredServer(serverId))
            return CommandResult<DirectoryListingView>.Rejected("server-not-discovered", "The server has not been discovered.");
        if (command.Directory is null)
            return CommandResult<DirectoryListingView>.Rejected("invalid-directory-path", "A directory path is required.");
        if (!VirtualPath.TryNormalizeDirectory(command.Directory, out var directory, out var error))
            return CommandResult<DirectoryListingView>.Rejected("invalid-directory-path", error);

        if (!state.FileSystem.TryListDirectory(serverId, directory, out var entries))
            return CommandResult<DirectoryListingView>.Rejected("directory-not-found", $"Directory not found: {command.Directory}");

        return CommandResult<DirectoryListingView>.Success(
            new DirectoryListingView(
                serverId.Value,
                directory,
                entries.Select(entry => new DirectoryEntryView(
                        entry.Name,
                        entry.Kind == FileSystemEntryKind.Directory))
                    .ToImmutableArray()));
    }
}
