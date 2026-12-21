using NullByte.Core.Gameplay.Factions;

namespace NullByte.Presentation.Terminal;

public sealed class FactionIdCompletionProvider : ITerminalCompletionProvider
{
    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        try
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
