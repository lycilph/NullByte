using NullByte.Domain.Networking;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetFileContentQuery(Guid ServerId, string Path) : IGameQuery<FileContentView?>;

internal sealed class GetFileContentQueryHandler : IGameQueryHandler<GetFileContentQuery, FileContentView?>
{
    public FileContentView? Handle(GetFileContentQuery query, NullByte.Domain.GameState state)
    {
        if (!state.Player.HasDiscoveredServer(new ServerId(query.ServerId)) ||
            !state.FileSystem.TryReadFile(new ServerId(query.ServerId), query.Path, out var content) ||
            content is null)
        {
            return null;
        }

        if (!state.FileSystem.TryGetFileTimes(new ServerId(query.ServerId), query.Path, out var times))
            throw new InvalidOperationException($"File metadata for '{query.Path}' could not be read.");

        return new FileContentView(query.ServerId, query.Path, content, times.Created, times.Modified);
    }
}
