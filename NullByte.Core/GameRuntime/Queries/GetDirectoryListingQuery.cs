using System.Collections.Immutable;
using NullByte.Domain.Networking;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetDirectoryListingQuery(Guid ServerId, string Directory)
    : IGameQuery<DirectoryListingView?>;

internal sealed class GetDirectoryListingQueryHandler
    : IGameQueryHandler<GetDirectoryListingQuery, DirectoryListingView?>
{
    public DirectoryListingView? Handle(GetDirectoryListingQuery query, NullByte.Domain.GameState state)
    {
        if (!state.Player.HasDiscoveredServer(new ServerId(query.ServerId)) ||
            !NullByte.Domain.Files.VirtualPath.TryNormalizeDirectory(query.Directory, out var directory, out _) ||
            !state.FileSystem.TryListDirectory(new ServerId(query.ServerId), directory, out var entries))
        {
            return null;
        }

        return new DirectoryListingView(
            query.ServerId,
            directory,
            entries.Select(entry => new DirectoryEntryView(
                    entry.Name,
                    entry.Kind == NullByte.Domain.Files.FileSystemEntryKind.Directory))
                .ToImmutableArray());
    }
}
}
