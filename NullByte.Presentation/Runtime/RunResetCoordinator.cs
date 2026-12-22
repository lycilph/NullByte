using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Presentation.Terminal;

namespace NullByte.Presentation.Runtime;

/// <summary>
/// Application-boundary reset fence: stops and awaits running scripts before delegating
/// run-state reset policy to Core's <see cref="InstallAugmentationsCommand"/>.
/// </summary>
public sealed class RunResetCoordinator
{
    private readonly IGame game;
    private readonly ScriptRunner scripts;

    public RunResetCoordinator(IGame game, ScriptRunner scripts)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(scripts);
        this.game = game;
        this.scripts = scripts;
    }

    public async Task<CommandResult<AugmentationInstallResult>> InstallAsync(
        Actor actor,
        CancellationToken cancellationToken)
    {
        var catalog = await game.QueryAsync(new GetAugmentationCatalogQuery(), cancellationToken)
            .ConfigureAwait(false);
        if (catalog.Queued.IsDefaultOrEmpty)
        {
            return CommandResult<AugmentationInstallResult>.Rejected(
                "no-queued-augmentations",
                "No augmentations are queued for installation.");
        }

        await scripts.CancelAllAsync().ConfigureAwait(false);
        return await game.SendAsync(new InstallAugmentationsCommand(), actor, cancellationToken)
            .ConfigureAwait(false);
    }
}
