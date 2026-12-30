using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Presentation.Settings;
using NullByte.Presentation.Application.Interface;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class FileCommands
{
    private readonly IGame game;
    private readonly IInterfaceSelection? interfaceSelection;
    private readonly Action<string>? openEditor;

    public FileCommands(
        IGame game,
        IInterfaceSelection? interfaceSelection = null,
        Action<string>? openEditor = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
        this.interfaceSelection = interfaceSelection;
        this.openEditor = openEditor;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "ls",
            "  ls [path]            List a directory",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesNavigation),
            ListAsync,
            [new TerminalArgumentCompletion(components.DirectoriesOnlyPaths)]),
        new(
            "cd",
            "  cd [path]            Change the working directory",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesNavigation),
            ChangeDirectoryAsync,
            [new TerminalArgumentCompletion(components.DirectoriesOnlyPaths)]),
        new(
            "pwd",
            "  pwd                  Print the working directory",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesNavigation),
            (_, _) => Task.FromResult(Pwd())),
        new(
            "cat",
            "  cat <path>           Print a file",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesRead),
            ReadFileAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "mkdir",
            "  mkdir <path>         Create a directory",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            MakeDirectoryAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "rm",
            "  rm [-r] <path>       Delete a file or directory",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            DeleteAsync,
            [
                new TerminalArgumentCompletion(components.RmOptionsOrPaths),
                new TerminalArgumentCompletion(
                    components.FilesAndDirectoriesPaths,
                    preceding => preceding.Count == 1 && IsRecursiveOption(preceding[0]))
            ]),
        new(
            "write",
            "  write <path> [text]  Create or replace a file",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            WriteFileAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "edit",
            "  edit <path>          Open a file in the Enhanced editor",
            () => interfaceSelection?.EffectiveInterface == InterfaceKind.Enhanced &&
                  TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            EditAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "rmdir",
            "  rmdir <path>         Delete an empty directory",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            RemoveDirectoryAsync,
            [new TerminalArgumentCompletion(components.DirectoriesOnlyPaths)]),
        new(
            "mv",
            "  mv <source> <destination>  Move or rename a file or directory",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            MoveAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths),
             new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "copy",
            "  copy, cp <source> <destination>  Copy a file",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            CopyAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths),
             new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "cp",
            "  copy, cp <source> <destination>  Copy a file",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            CopyAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths),
             new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)]),
        new(
            "scp",
            "  scp <file...> <hostname>  Copy files to a server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.FilesManage),
            CopyToServerAsync,
            [new TerminalArgumentCompletion(new CompositeCompletionProvider(
                components.FilesAndDirectoriesPaths, components.DiscoveredServers))],
            repeatLastArgument: true)
    ];

    public async Task<IReadOnlyList<TerminalEntry>> ListAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [TerminalFormat.Error("Usage: ls [path]")];

        var player = game.Current.Player;
        var directory = arguments.Count == 1 ? player.CurrentDirectory : string.Empty;
        if (arguments.Count == 2 &&
            !VirtualPath.TryResolveDirectory(player.CurrentDirectory, arguments[1], out directory, out var error))
        {
            return [TerminalFormat.Error(error)];
        }

        var listing = await game.QueryAsync(new GetDirectoryListingQuery(player.CurrentServer, directory), cancellationToken);
        if (listing is null)
            return [TerminalFormat.Error($"Directory '{TerminalFormat.Path(directory)}' does not exist.")];

        if (listing.Entries.IsDefaultOrEmpty)
            return [new("(empty directory)", TerminalEntryKind.System)];

        var text = string.Join("  ", listing.Entries.Select(entry => entry.IsDirectory ? entry.Name + "/" : entry.Name));
        return [new(text, TerminalEntryKind.Output)];
    }

    public async Task<IReadOnlyList<TerminalEntry>> ChangeDirectoryAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count > 2)
            return [TerminalFormat.Error("Usage: cd [path]")];

        var path = arguments.Count == 2 ? arguments[1] : "/";
        var result = await game.SendAsync(new ChangeDirectoryCommand(path), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Directory: {TerminalFormat.Path(result.Value!)}", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to change directory.")];
    }

    public IReadOnlyList<TerminalEntry> Pwd()
    {
        var player = game.Current.Player;
        return [new(TerminalFormat.Path(player.CurrentDirectory), TerminalEntryKind.Output)];
    }

    public async Task<IReadOnlyList<TerminalEntry>> ReadFileAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: cat <path>")];

        var result = await game.SendAsync(new ReadFileCommand(arguments[1]), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new(result.Value!.Content, TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to read file.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> MakeDirectoryAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: mkdir <path>")];

        var result = await game.SendAsync(new MakeDirectoryCommand(arguments[1]), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Created directory {TerminalFormat.Path(result.Value!)}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to create directory.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> DeleteAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var recursive = false;
        var paths = new List<string>();
        foreach (var argument in arguments.Skip(1))
        {
            if (IsRecursiveOption(argument))
                recursive = true;
            else if (argument.StartsWith('-'))
                return [TerminalFormat.Error($"Unknown option '{argument}'.")];
            else
                paths.Add(argument);
        }

        if (paths.Count != 1)
            return [TerminalFormat.Error("Usage: rm [-r] <path>")];

        var result = await game.SendAsync(new DeletePathCommand(paths[0], recursive), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Deleted {TerminalFormat.Path(result.Value!)}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to delete path.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> WriteFileAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count < 2)
            return [TerminalFormat.Error("Usage: write <path> [text]")];

        var content = arguments.Count > 2 ? string.Join(' ', arguments.Skip(2)) : string.Empty;
        var result = await game.SendAsync(new WriteFileCommand(arguments[1], content), Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Wrote {TerminalFormat.Path(result.Value!)}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "Unable to write file.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> EditAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: edit <path>")];
        if (openEditor is null)
            return [TerminalFormat.Error("The editor is available in the Enhanced interface.")];

        var player = game.Current.Player;
        if (!VirtualPath.TryResolveFile(player.CurrentDirectory, arguments[1], out var normalized, out var error))
            return [TerminalFormat.Error(error)];

        var details = await game
            .QueryAsync(new GetServerDetailsQuery(player.CurrentServer), cancellationToken)
            .ConfigureAwait(false);
        if (details is null)
            return [TerminalFormat.Error($"Server '{player.CurrentServer}' is unavailable.")];

        var existing = await game
            .QueryAsync(new GetServerFileContentQuery(details.ServerId, normalized), cancellationToken)
            .ConfigureAwait(false);
        if (existing is null)
        {
            var created = await game
                .SendAsync(
                    new SaveServerFileCommand(details.ServerId, normalized, string.Empty, CreateParents: true),
                    Actor.Terminal,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!created.IsSuccess)
                return [TerminalFormat.Error(created.Message ?? "Unable to create the file.")];
        }

        openEditor("/" + normalized);
        return [];
    }

    private static bool IsRecursiveOption(string argument) => argument is "-r" or "--recursive";

    public Task<IReadOnlyList<TerminalEntry>> RemoveDirectoryAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        arguments.Count == 2
            ? SendPathCommandAsync(new RemoveDirectoryCommand(arguments[1]), "Deleted directory", cancellationToken)
            : Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error("Usage: rmdir <path>")]);

    public Task<IReadOnlyList<TerminalEntry>> MoveAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        arguments.Count == 3
            ? SendPathCommandAsync(new MovePathCommand(arguments[1], arguments[2]), "Moved to", cancellationToken)
            : Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error("Usage: mv <source> <destination>")]);

    public Task<IReadOnlyList<TerminalEntry>> CopyAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken) =>
        arguments.Count == 3
            ? SendPathCommandAsync(new CopyFileCommand(arguments[1], arguments[2]), "Copied to", cancellationToken)
            : Task.FromResult<IReadOnlyList<TerminalEntry>>([TerminalFormat.Error("Usage: copy <source> <destination>")]);

    private async Task<IReadOnlyList<TerminalEntry>> SendPathCommandAsync(
        ICommand<string> command, string action, CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(command, Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"{action} {TerminalFormat.Path(result.Value!)}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "File operation failed.")];
    }

    public async Task<IReadOnlyList<TerminalEntry>> CopyToServerAsync(
        IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count < 3)
            return [TerminalFormat.Error("Usage: scp <file...> <hostname>")];
        var result = await game.SendAsync(
            new CopyToServerCommand([.. arguments.Skip(1).Take(arguments.Count - 2)], arguments[^1]),
            Actor.Terminal, cancellationToken);
        return result.IsSuccess
            ? [new($"Files {string.Join(", ", result.Value)} copied to {arguments[^1]}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(result.Message ?? "File copy failed.")];
    }
}
