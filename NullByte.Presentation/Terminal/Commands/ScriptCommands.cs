using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class ScriptCommands
{
    private readonly IGame game;
    private readonly ScriptRunner scripts;

    public ScriptCommands(IGame game, ScriptRunner scripts)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "run",
            "  run <path>           Run a C# script from the current server",
            () => TerminalCapabilities.IsUnlocked(game, UnlockIds.ScriptsExecute),
            RunAsync,
            [new TerminalArgumentCompletion(components.FilesAndDirectoriesPaths)])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> RunAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        if (arguments.Count != 2)
            return [TerminalFormat.Error("Usage: run <path>")];

        var player = game.Current.Player;
        if (!VirtualPath.TryResolveFile(player.CurrentDirectory, arguments[1], out var path, out var error))
            return [TerminalFormat.Error(error)];

        var file = await game.QueryAsync(new GetFileContentQuery(player.CurrentServer, path), cancellationToken);
        if (file is null)
            return [TerminalFormat.Error($"File '{TerminalFormat.Path(path)}' does not exist.")];

        scripts.Start(player.CurrentServer, path, file.Content, cancellationToken);
        return [];
    }
}
