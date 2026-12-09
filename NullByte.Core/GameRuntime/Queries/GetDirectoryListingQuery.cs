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
            !state.FileSystem.TryListDirectory(new ServerId(query.ServerId), query.Directory, out var entries))
        {
            return null;
        }

        return new DirectoryListingView(
            query.ServerId,
            query.Directory,
            entries.Select(entry => new DirectoryEntryView(
                    entry.Name,
                    entry.Kind == NullByte.Domain.Files.FileSystemEntryKind.Directory))
                .ToImmutableArray());
    }
}
