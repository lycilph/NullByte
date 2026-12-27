using NullByte.Core.Gameplay.Factions;

namespace NullByte.Presentation.Terminal;

public sealed class FactionIdCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var view = await context.Game
            .QueryAsync(new GetFactionsQuery(), cancellationToken)
            .ConfigureAwait(false);
        if (view.Factions.IsDefaultOrEmpty)
            return [];

        var subcommand = request.PrecedingArguments.Count > 0 ? request.PrecedingArguments[0] : string.Empty;
        if (string.Equals(subcommand, "join", StringComparison.OrdinalIgnoreCase))
        {
            return view.Factions
                .Where(faction => faction.IsInvited && !faction.IsJoined)
                .Select(faction => faction.Id)
                .ToArray();
        }
        if (string.Equals(subcommand, "work", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(subcommand, "buy", StringComparison.OrdinalIgnoreCase))
        {
            return view.Factions
                .Where(faction => faction.IsJoined)
                .Select(faction => faction.Id)
                .ToArray();
        }

        return view.Factions.Select(faction => faction.Id).ToArray();
    }
}
