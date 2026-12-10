using NullByte.Core.GameRuntime.Queries;

namespace NullByte.Core.Terminal.Commands;

/// <summary>Requests that Presentation open a virtual file in the workspace editor.</summary>
internal sealed class EditTerminalCommand : ICommand, ICommandCompleter
{
    public CommandDescriptor Descriptor { get; } =
        new("edit", "Open a file in the workspace editor.", "edit <filename>",
            Arguments: [new("filename", "Virtual file path to open.", true)]);

    public TerminalResult Execute(CommandContext context, IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 1 || string.IsNullOrWhiteSpace(arguments[0]))
            return TerminalResult.Continue(
                new TerminalOutputEntry($"Usage: {Descriptor.Usage}", TerminalOutputKind.System));

        context.RequestEditor(arguments[0]);
        return TerminalResult.Continue();
    }

    public async Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context)
    {
        var profile = await context.Queries.QueryAsync(
            new GetPlayerProfileQuery(), context.CancellationToken).ConfigureAwait(false);
        if (profile.CurrentServerId is not { } serverId)
            return [];

        var current = context.CurrentArgument;
        var slash = current.LastIndexOf('/');
        var requestedParent = slash < 0 ? string.Empty : current[..slash];
        var leaf = slash < 0 ? current : current[(slash + 1)..];
        var basePath = current.StartsWith('/') || profile.CurrentDirectory.Length == 0
            ? requestedParent.TrimStart('/')
            : profile.CurrentDirectory + (requestedParent.Length == 0 ? string.Empty : "/" + requestedParent);
        var replacePrefix = slash < 0 ? string.Empty : current[..(slash + 1)];

        var listing = await context.Queries.QueryAsync(
            new GetDirectoryListingQuery(serverId, basePath),
            context.CancellationToken).ConfigureAwait(false);
        if (listing is null)
            return [];

        return listing.Entries
            .Where(entry => entry.Name.StartsWith(leaf, StringComparison.OrdinalIgnoreCase))
            .Select(entry => new CommandSuggestion(
                entry.Name + (entry.IsDirectory ? "/" : string.Empty),
                replacePrefix + entry.Name + (entry.IsDirectory ? "/" : string.Empty)))
            .OrderBy(suggestion => suggestion.DisplayText, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
