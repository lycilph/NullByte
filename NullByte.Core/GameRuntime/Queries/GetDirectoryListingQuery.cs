using System.Collections.Immutable;
using NullByte.Domain.Networking;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetDirectoryListingQuery(ServerId ServerId, string Directory)
    : IGameQuery<DirectoryListingView?>;

internal sealed class GetDirectoryListingQueryHandler
    : IGameQueryHandler<GetDirectoryListingQuery, DirectoryListingView?>
{
    public DirectoryListingView? Handle(GetDirectoryListingQuery query, NullByte.Domain.GameState state)
    {
        if (!state.Player.HasDiscoveredServer(query.ServerId) ||
            !state.FileSystem.TryListDirectory(query.ServerId, query.Directory, out var entries))
        {
            return null;
        }

        return new DirectoryListingView(
            query.ServerId.Value,
            query.Directory,
            entries.Select(entry => new DirectoryEntryView(
                    entry.Name,
                    entry.Kind == NullByte.Domain.Files.FileSystemEntryKind.Directory))
                .ToImmutableArray());
    }
}
