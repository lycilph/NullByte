using NullByte.Core.Gameplay.Factions;

namespace NullByte.Presentation.Terminal;

public sealed class FactionWorkKindCompletionProvider : ITerminalCompletionProvider
{
    public async Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        if (request.PrecedingArguments.Count < 2)
            return [];

        var factionInput = request.PrecedingArguments[1];
        try
        {
            var view = await context.Game
                .QueryAsync(new GetFactionsQuery(), cancellationToken)
                .ConfigureAwait(false);
            var faction = view.Factions.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, factionInput, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(candidate.Name, factionInput, StringComparison.OrdinalIgnoreCase));
            return faction is null || faction.WorkKinds.IsDefaultOrEmpty
                ? []
                : faction.WorkKinds.Select(kind => kind.ToString().ToLowerInvariant()).ToArray();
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
