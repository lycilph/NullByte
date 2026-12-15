using NullByte.Domain.Files;

namespace NullByte.Core.Terminal.Commands;

internal static class ScriptCommandArguments
{
    public static TerminalResult UsageResult(string usage) =>
        TerminalResult.Continue(new TerminalOutputEntry($"Usage: {usage}", TerminalOutputKind.System));

    public static bool TryParse(
        IReadOnlyList<string> arguments,
        bool allowScriptArgs,
        out string filename,
        out int threads,
        out IReadOnlyList<string> scriptArgs)
    {
        filename = string.Empty;
        threads = 1;
        scriptArgs = [];

        if (arguments.Count == 0)
            return false;

        // A leading flag where the filename belongs is a usage error, not a path.
        if (arguments[0].StartsWith('-'))
            return false;

        filename = arguments[0];
        var index = 1;
        if (index < arguments.Count && arguments[index] == "-t")
        {
            if (index + 1 >= arguments.Count || !int.TryParse(arguments[index + 1], out threads) || threads < 1)
                return false;
            index += 2;
        }

        if (!allowScriptArgs && index < arguments.Count)
            return false;

        scriptArgs = arguments.Skip(index).ToArray();
        return true;
    }

    public static async Task<(ServerDetailsView Details, string Directory)?> ResolveCurrentAsync(RoutineContext context)
    {
        var profile = await context.Queries.QueryAsync(
            new GetPlayerProfileQuery()).ConfigureAwait(false);
        if (profile.CurrentServerId is not { } currentServerId)
            return null;

        var details = await context.Queries.QueryAsync(
            new GetServerDetailsQuery(currentServerId)).ConfigureAwait(false);
        return details is null ? null : (details, profile.CurrentDirectory);
    }

    public static string? ResolveFilename(string currentDirectory, string typed, RoutineContext context)
    {
        if (PathResolver.TryResolveFile(currentDirectory, typed, out var resolved, out var error))
            return resolved;

        context.PublishOutput(new TerminalOutputEntry($"Invalid file name '{typed}': {error}", TerminalOutputKind.System));
        return null;
    }
}
