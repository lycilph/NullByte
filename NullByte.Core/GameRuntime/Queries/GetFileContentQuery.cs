using NullByte.Domain.Networking;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetFileContentQuery(ServerId ServerId, string Path) : IGameQuery<FileContentView?>;

internal sealed class GetFileContentQueryHandler : IGameQueryHandler<GetFileContentQuery, FileContentView?>
{
    public FileContentView? Handle(GetFileContentQuery query, NullByte.Domain.GameState state)
    {
        if (!state.Player.HasDiscoveredServer(query.ServerId) ||
            !state.FileSystem.TryReadFile(query.ServerId, query.Path, out var content) ||
            content is null)
        {
            return null;
        }

        if (!state.FileSystem.TryGetFileTimes(query.ServerId, query.Path, out var times))
            throw new InvalidOperationException($"File metadata for '{query.Path}' could not be read.");

        return new FileContentView(query.ServerId.Value, query.Path, content, times.Created, times.Modified);
    }
}
