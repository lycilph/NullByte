using NullByte.Core.Services;
using NullByte.Core.Simulation;

namespace NullByte.Core.Systems;

/// <summary>
/// Looks now and then whether a faction has begun to invite the player.
/// </summary>
/// <remarks>Runs on the game thread, driven by <see cref="GameLoop"/>.</remarks>
public sealed class FactionSystem : ISimulationSystem
{
    /// <summary>How much game time passes between two looks.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(2);

    private readonly FactionService factions;
    private TimeSpan sinceLastCheck;

    public FactionSystem(FactionService factions)
    {
        this.factions = factions ?? throw new ArgumentNullException(nameof(factions));
    }

    /// <inheritdoc />
    public void Update(TimeSpan delta)
    {
        if (delta <= TimeSpan.Zero)
            return;

        sinceLastCheck += delta;

        if (sinceLastCheck < CheckInterval)
            return;

        sinceLastCheck = TimeSpan.Zero;
        factions.UpdateInvitations();
    }
}
