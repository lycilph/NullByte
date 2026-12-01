using DebuggerDisplayAttribute = System.Diagnostics.DebuggerDisplayAttribute;

using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Formulas;
using NullByte.Core.World;

namespace NullByte.Core.Services;

/// <summary>
/// Installs the augmentations the player has bought. That is the game's prestige: the run starts over,
/// and the player keeps what the augmentations give them, the favor their reputation turned into, and their
/// home files and the programs they own.
/// </summary>
/// <remarks>
/// This only builds the state the next run starts from; it does not change the current one. The host then
/// replaces the running session with a new one that starts from it.
/// </remarks>
[DebuggerDisplay("Queued: {gameState.Augmentations.Queued.Count}")]
public sealed class PrestigeService
{
    private readonly GameState gameState;
    private readonly ProgressionFormulas progression;
    private readonly Func<NarrativeProgressionMode, GameState> createFreshState;

    /// <param name="gameState">The state of the run that is ending.</param>
    /// <param name="progression">Turns reputation into favor.</param>
    /// <param name="createFreshState">Makes the state of a new game. Omit it to use the shipped world.</param>
    public PrestigeService(
        GameState gameState,
        ProgressionFormulas progression,
        Func<NarrativeProgressionMode, GameState>? createFreshState = null)
    {
        this.gameState = gameState ?? throw new ArgumentNullException(nameof(gameState));
        this.progression = progression ?? throw new ArgumentNullException(nameof(progression));
        this.createFreshState = createFreshState ?? InitialGameStateFactory.Create;
    }

    /// <summary>Gets whether there is anything to install: at least one augmentation has been bought.</summary>
    public bool CanInstall => gameState.Augmentations.Queued.Count > 0;

    /// <summary>Gets the favor the factions will give for the reputation earned in this run, per faction. Factions that give none are left out.</summary>
    public IReadOnlyDictionary<string, double> GetFavorGains()
    {
        var gains = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

        foreach (var (faction, reputation) in gameState.Factions.Reputation)
        {
            var gain = progression.CalculateFavorGain(reputation, gameState.Factions.GetFavor(faction));

            if (gain > 0)
                gains[faction] = gain;
        }

        return gains;
    }

    /// <summary>
    /// Builds the state the next run starts from. Nothing is changed in the current state.
    /// </summary>
    /// <exception cref="InvalidOperationException">No augmentation has been bought.</exception>
    public GameState CreateNextState()
    {
        if (!CanInstall)
            throw new InvalidOperationException("There are no augmentations to install.");

        var next = createFreshState(gameState.Narrative.Mode);

        CarryOverNarrative(next);
        CarryOverAugmentations(next);
        CarryOverFavor(next);
        CarryOverPrograms(next);
        CarryOverHomeFiles(next);

        return next;
    }

    private void CarryOverNarrative(GameState next)
    {
        var from = gameState.Narrative;
        var to = next.Narrative;

        to.Mode = from.Mode;

        foreach (var capability in from.UnlockedCapabilities)
            to.UnlockCapability(capability);

        foreach (var milestone in from.CompletedMilestones)
            to.CompleteMilestone(milestone);

        foreach (var message in from.DeliveredMessages)
            to.DeliverMessage(message);

        foreach (var discovery in from.DiscoveredDiscoveries)
            to.DiscoverDiscovery(discovery);

        foreach (var dialogue in from.CompletedDialogues)
            to.CompleteDialogue(dialogue);

        foreach (var (node, reply) in from.DialogueChoices)
            to.RecordDialogueChoice(node, reply);
    }

    private void CarryOverAugmentations(GameState next)
    {
        var from = gameState.Augmentations;
        var to = next.Augmentations;

        foreach (var (name, level) in from.Installed)
            to.SetInstalled(name, level);

        foreach (var name in from.Queued)
            to.SetInstalled(name, to.GetInstalledLevel(name) + 1);

        to.InstallCount = from.InstallCount + 1;
    }

    private void CarryOverFavor(GameState next)
    {
        var from = gameState.Factions;

        foreach (var (faction, favor) in from.Favor)
            next.Factions.SetFavor(faction, favor);

        foreach (var (faction, gain) in GetFavorGains())
            next.Factions.SetFavor(faction, from.GetFavor(faction) + gain);
    }

    // Programs are permanent: the player owns them across runs.
    private void CarryOverPrograms(GameState next)
    {
        foreach (var program in gameState.Player.OwnedProgramIds)
            next.Player.AddOwnedProgram(program);
    }

    private void CarryOverHomeFiles(GameState next)
    {
        var oldHome = gameState.Network.GetServer(gameState.Player.HomeServerId).Hostname;
        var newHome = next.Network.GetServer(next.Player.HomeServerId).Hostname;

        foreach (var directory in gameState.FileSystem.ListDirectories(oldHome))
            next.FileSystem.RestoreDirectory(newHome, directory);

        foreach (var file in gameState.FileSystem.ListFiles(oldHome))
        {
            if (!gameState.FileSystem.TryReadFile(oldHome, file, out var content) || content is null)
                continue;

            if (!gameState.FileSystem.TryGetFileTimes(oldHome, file, out var times))
                continue;

            next.FileSystem.RestoreFile(newHome, file, content, times.Created, times.Modified);
        }
    }
}
