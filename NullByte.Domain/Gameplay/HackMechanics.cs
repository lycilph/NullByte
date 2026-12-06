using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Domain.Gameplay;

/// <summary>
/// Applies the first hack attempt rules to the authoritative player and target server.
/// Timing and random-number generation are deliberately supplied by the caller.
/// </summary>
public static class HackMechanics
{
    public static HackOutcome Complete(
        Player player,
        Server target,
        HackConfiguration configuration,
        double successRoll)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(configuration);

        if (!double.IsFinite(successRoll) || successRoll is < 0 or >= 1)
            throw new ArgumentOutOfRangeException(nameof(successRoll));

        var succeeded = successRoll < configuration.SuccessChance;
        var reward = succeeded
            ? decimal.Round(target.Money * configuration.RewardFraction, 2, MidpointRounding.ToZero)
            : 0m;

        // Every completed attempt raises security; cancellation never calls this method.
        target.SetSecurity(target.Security + configuration.SecurityIncrease);

        if (reward > 0)
        {
            target.SetMoney(target.Money - reward);
            player.AddMoney(reward);
        }

        return new HackOutcome(succeeded, reward, target.Security);
    }
}
