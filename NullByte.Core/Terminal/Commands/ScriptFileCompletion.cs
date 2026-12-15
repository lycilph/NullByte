namespace NullByte.Core.Terminal.Commands;

internal static class ScriptFileCompletion
{
    public static async Task<IReadOnlyList<CommandSuggestion>> GetAsync(CompletionContext context)
    {
        if (context.ArgumentIndex != 0)
            return [];

        var current = context.CurrentArgument;
        var profile = await context.Queries.QueryAsync(
            new GetPlayerProfileQuery(),
            context.CancellationToken).ConfigureAwait(false);
        if (profile.CurrentServerId is not { } currentServerId)
            return [];

        var slash = current.LastIndexOf('/');
        var requestedParent = slash < 0 ? "" : current[..slash];
        var leaf = slash < 0 ? current : current[(slash + 1)..];
        var basePath = current.StartsWith('/') || profile.CurrentDirectory.Length == 0
            ? requestedParent.TrimStart('/')
            : profile.CurrentDirectory + (requestedParent.Length == 0 ? "" : "/" + requestedParent);
        var replacePrefix = slash < 0 ? "" : current[..(slash + 1)];

        var listing = await context.Queries.QueryAsync(
            new GetDirectoryListingQuery(currentServerId, basePath),
            context.CancellationToken).ConfigureAwait(false);
        if (listing is null)
            return [];

        return listing.Entries
            .Where(item => !item.IsDirectory)
            .Where(item => item.Name.StartsWith(leaf, StringComparison.OrdinalIgnoreCase))
            .Select(item => new CommandSuggestion(item.Name, replacePrefix + item.Name))
            .OrderBy(item => item.DisplayText, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
