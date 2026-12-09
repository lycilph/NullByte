using NullByte.Domain.Networking;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetFileContentQuery(Guid ServerId, string Path) : IGameQuery<FileContentView?>;

internal sealed class GetFileContentQueryHandler : IGameQueryHandler<GetFileContentQuery, FileContentView?>
{
    public FileContentView? Handle(GetFileContentQuery query, NullByte.Domain.GameState state)
    {
        if (!state.Player.HasDiscoveredServer(new ServerId(query.ServerId)) ||
            !NullByte.Domain.Files.VirtualPath.TryNormalizeFile(query.Path, out var path, out _) ||
            !state.FileSystem.TryReadFile(new ServerId(query.ServerId), path, out var content) ||
            content is null)
        {
            return null;
        }

        if (!state.FileSystem.TryGetFileTimes(new ServerId(query.ServerId), path, out var times))
            throw new InvalidOperationException($"File metadata for '{path}' could not be read.");

        return new FileContentView(query.ServerId, path, content, times.Created, times.Modified);
    }
}
}
