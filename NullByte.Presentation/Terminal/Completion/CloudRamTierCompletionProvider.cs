using NullByte.Core.Gameplay.CloudServers;
using System.Globalization;

namespace NullByte.Presentation.Terminal;

public sealed class CloudRamTierCompletionProvider : GuardedCompletionProvider
{
    protected override async Task<IReadOnlyList<string>> ResolveAsync(
        TerminalCompletionContext context,
        TerminalCompletionRequest request,
        CancellationToken cancellationToken)
    {
        var view = await context.Game
            .QueryAsync(new GetCloudServersQuery(), cancellationToken)
            .ConfigureAwait(false);
        return view.RamTiers
            .Select(tier => tier.ToString(CultureInfo.InvariantCulture))
            .ToArray();
    }
}
