using NullByte.Core.Contracts;
using System.Globalization;

namespace NullByte.Presentation.Terminal;

public sealed class TerminalOperationCompletionProvider : ITerminalCompletionProvider
{
    public Task<IReadOnlyList<string>> GetCandidatesAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(request);

        IReadOnlyList<string> candidates = context.Game.Current.Operations.Active
            .Where(operation => operation.Owner == Actor.Terminal)
            .Select(operation => operation.Id.ToString(CultureInfo.InvariantCulture))
            .ToArray();
        return Task.FromResult(candidates);
    }
}
