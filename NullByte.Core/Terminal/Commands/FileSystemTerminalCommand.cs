using NullByte.Core.Files;
using System.Collections.Immutable;

namespace NullByte.Core.Terminal.Commands;

internal sealed class FileSystemTerminalCommand(string name, string description, string usage, FileOperationKind operation, string[]? aliases = null)
    : IRoutine, IRoutineCompleter
{
    public RoutineDescriptor Descriptor { get; } = new(name, description, usage, Aliases: aliases, Arguments: ArgumentsFor(name), RequiredCapabilityId: GetRequiredCapabilityId(operation));

    public TerminalResult Execute(RoutineContext context, IReadOnlyList<string> arguments)
    {
        if (!HasValidArgumentCount(arguments.Count))
            return TerminalResult.Continue(new TerminalOutputEntry($"Usage: {usage}", TerminalOutputKind.System));
        var outputSequence = context.BeginAsyncOutput();
        _ = ReportAsync(context, arguments, outputSequence);
        return TerminalResult.Continue();
    }

    public async Task<IReadOnlyList<CommandSuggestion>> GetCompletionsAsync(CompletionContext context)
    {
        var current = context.CurrentArgument;
        if (operation == FileOperationKind.Remove && current is "-r" or "-R") return [];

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

        var fileSuggestions = listing.Entries
            .Where(item => item.Name.StartsWith(leaf, StringComparison.OrdinalIgnoreCase))
            .Where(item => operation switch
            {
                FileOperationKind.ChangeDirectory or FileOperationKind.MakeDirectory or FileOperationKind.RemoveDirectory => item.IsDirectory,
                _ => true
            })
            .Select(item => new CommandSuggestion(
                item.Name + (item.IsDirectory ? "/" : ""),
                replacePrefix + item.Name + (item.IsDirectory ? "/" : "")))
            .OrderBy(item => item.DisplayText, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // SCP accepts a variable number of source files, so any argument after
        // the first may still be another source file or the destination hostname.
        if (operation != FileOperationKind.Copy || context.ArgumentIndex == 0)
            return fileSuggestions;

        var network = await context.Queries.QueryAsync(
            new GetNetworkOverviewQuery(),
            context.CancellationToken).ConfigureAwait(false);

        return fileSuggestions
            .Concat(network.DiscoveredServers.Select(server =>
                new CommandSuggestion(server.Hostname, server.Hostname)))
            .OrderBy(suggestion => suggestion.DisplayText, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private bool HasValidArgumentCount(int count) => operation switch
    {
        FileOperationKind.List or FileOperationKind.ChangeDirectory => count <= 1,
        FileOperationKind.PrintWorkingDirectory => count == 0,
        FileOperationKind.Read or FileOperationKind.MakeDirectory or FileOperationKind.RemoveDirectory => count == 1,
        FileOperationKind.Remove => count is 1 or 2,
        FileOperationKind.Move => count == 2,
        FileOperationKind.CopyFile => count == 2,
        FileOperationKind.Copy => count >= 2,
        _ => false
    };

    private async Task ReportAsync(
        RoutineContext context,
        IReadOnlyList<string> arguments,
        IDisposable outputSequence)
    {
        using var outputScope = outputSequence;
        try
        {
            var result = await context.Game.SubmitAsync(
                new FileOperationCommand(operation, arguments.ToImmutableArray()), RoutineContext.TerminalActor).ConfigureAwait(false);
            if (!result.IsSuccess || result.Value is null)
            {
                context.PublishOutput(new TerminalOutputEntry(result.Message ?? $"{name} failed.", TerminalOutputKind.System));
                return;
            }
            foreach (var line in result.Value.Output)
                context.PublishOutput(new TerminalOutputEntry(line));
        }
        catch (Exception exception)
        {
            context.PublishOutput(new TerminalOutputEntry($"{name} failed: {exception.Message}", TerminalOutputKind.System));
        }
    }

    private static string GetRequiredCapabilityId(FileOperationKind operation) => operation switch
    {
        FileOperationKind.List or FileOperationKind.ChangeDirectory or FileOperationKind.PrintWorkingDirectory => "files.navigation",
        FileOperationKind.Read => "files.read",
        _ => "files.manage"
    };

    private static IReadOnlyList<RoutineArgumentDescriptor>? ArgumentsFor(string name) => name switch
    {
        "ls" => [new("directory", "Directory to list.", false)],
        "cd" => [new("directory", "Directory to enter; defaults to root.", false)],
        "cat" => [new("filename", "File to display.", true)],
        "mkdir" => [new("directory", "Directory to create.", true)],
        "rmdir" => [new("directory", "Empty directory to remove.", true)],
        "rm" => [new("path", "File or directory to remove.", true)],
        "mv" => [new("source", "Source path.", true), new("destination", "Destination path.", true)],
        "copy" => [new("source", "Source file.", true), new("destination", "Destination file or directory.", true)],
        "scp" => [new("file...", "Files to copy followed by a destination hostname.", true)],
        _ => null
    };
}
