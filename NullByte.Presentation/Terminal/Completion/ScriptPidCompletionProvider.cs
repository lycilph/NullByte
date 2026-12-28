using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Scripting;
using System.Globalization;

namespace NullByte.Presentation.Terminal;

/// <summary>Offers active script process IDs across discovered servers for <c>kill</c>.</summary>
public sealed class ScriptPidCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var overview = await context.Game
            .QueryAsync(new GetNetworkOverviewQuery(), cancellationToken)
            .ConfigureAwait(false);
        var pids = new List<string>();
        foreach (var server in overview.Servers)
        {
            var processes = await context.Game
                .QueryAsync(new GetScriptProcessesQuery(server.ServerId), cancellationToken)
                .ConfigureAwait(false);
            foreach (var process in processes)
                pids.Add(process.Pid.ToString(CultureInfo.InvariantCulture));
        }

        return pids;
    }
}
