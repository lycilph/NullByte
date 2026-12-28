using NullByte.Core.Gameplay.Files;

namespace NullByte.Presentation.Terminal;

public enum PathCompletionMode
{
    DirectoriesOnly,
    FilesAndDirectories,
    FilesOnly
}

public sealed class PathCompletionProvider : ITerminalCompletionProvider
{
    private readonly PathCompletionMode mode;

    public PathCompletionProvider(PathCompletionMode mode)
    {
        this.mode = mode;
    }

    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        var token = request.CurrentToken;
        var slash = token.LastIndexOf('/');
        var directoryPrefix = slash < 0 ? string.Empty : token[..(slash + 1)];
        var namePrefix = slash < 0 ? token : token[(slash + 1)..];
        var player = context.Game.Current.Player;
        if (!VirtualPath.TryResolveDirectory(player.CurrentDirectory, directoryPrefix, out var directory, out _))
            return [];

        try
        {
            var listing = await context.Game
                .QueryAsync(new GetDirectoryListingQuery(player.CurrentServer, directory), cancellationToken)
                .ConfigureAwait(false);
            if (listing is null)
                return [];

            var candidates = new List<string>();
            foreach (var entry in listing.Entries)
            {
                if (mode == PathCompletionMode.DirectoriesOnly && !entry.IsDirectory)
                    continue;
                if (mode == PathCompletionMode.FilesOnly && entry.IsDirectory)
                    continue;
                if (!entry.Name.StartsWith(namePrefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                candidates.Add(directoryPrefix + entry.Name + (entry.IsDirectory ? "/" : string.Empty));
            }

            return candidates;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return [];
        }
    }
}
