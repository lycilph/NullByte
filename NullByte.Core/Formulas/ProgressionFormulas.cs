using NullByte.Core.Configuration;
using NullByte.Core.Domain.Progression;

namespace NullByte.Core.Formulas;

/// <summary>
/// Calculates favor, donations and what augmentations cost.
/// </summary>
/// <remarks>This class holds no game state.</remarks>
public sealed class ProgressionFormulas
{
    private readonly BalanceConfig balance;
    private readonly IModifierSource modifiers;

    public ProgressionFormulas(BalanceConfig balance, IModifierSource? modifiers = null)
    {
        this.balance = balance
            ?? throw new ArgumentNullException(nameof(balance));

        this.modifiers = modifiers ?? PlayerModifiers.None;
    }

    /// <summary>
    /// Calculates how many points of favor a faction gives for the reputation earned in a run.
    /// Each point asks for more reputation than the one before, starting from the favor the player already has.
    /// </summary>
    public double CalculateFavorGain(double reputation, double currentFavor)
    {
        if (!double.IsFinite(reputation) || reputation < 0)
            throw new ArgumentOutOfRangeException(nameof(reputation), reputation, "Reputation must be finite and non-negative.");

        if (!double.IsFinite(currentFavor) || currentFavor < 0)
            throw new ArgumentOutOfRangeException(nameof(currentFavor), currentFavor, "Favor must be finite and non-negative.");

        var gain = 0;
        var remaining = reputation;
        var required = balance.FavorReputationBase * Math.Pow(balance.FavorReputationGrowth, currentFavor);

        while (remaining >= required && required > 0)
        {
            gain++;
            remaining -= required;
            required *= balance.FavorReputationGrowth;
        }

        return gain;
    }

    /// <summary>Gets whether a faction takes donations from a player with this much favor.</summary>
    public bool CanDonate(double favor) => favor >= balance.DonationFavorRequirement;

    /// <summary>Calculates the reputation a donation of money buys.</summary>
    public double CalculateDonationReputation(double money)
    {
        if (!double.IsFinite(money) || money < 0)
            throw new ArgumentOutOfRangeException(nameof(money), money, "Money must be finite and non-negative.");

        return money / balance.DonationMoneyPerReputation
            * balance.FactionReputationMultiplier
            * modifiers.Get(ModifierKind.FactionReputation);
    }

    /// <summary>
    /// Calculates the price of an augmentation.
    /// </summary>
    /// <param name="augmentation">The augmentation.</param>
    /// <param name="queuedCount">How many augmentations have been bought in this run so far.</param>
    /// <param name="ownedLevels">How many levels of this augmentation the player has, installed or bought (matters if it is repeatable).</param>
    public double CalculateAugmentationPrice(AugmentationDefinition augmentation, int queuedCount, int ownedLevels)
    {
        ArgumentNullException.ThrowIfNull(augmentation);
        ArgumentOutOfRangeException.ThrowIfNegative(queuedCount);
        ArgumentOutOfRangeException.ThrowIfNegative(ownedLevels);

        var repeatable = augmentation.Repeatable ? Math.Pow(balance.RepeatableAugmentationCostGrowth, ownedLevels) : 1.0;

        return augmentation.BasePrice
            * balance.AugmentationPriceMultiplier
            * Math.Pow(balance.AugmentationQueuePriceGrowth, queuedCount)
            * repeatable;
    }

    /// <summary>Calculates the reputation with the selling faction that an augmentation asks for.</summary>
    public double CalculateAugmentationReputation(AugmentationDefinition augmentation, int ownedLevels)
    {
        ArgumentNullException.ThrowIfNull(augmentation);
        ArgumentOutOfRangeException.ThrowIfNegative(ownedLevels);

        var repeatable = augmentation.Repeatable ? Math.Pow(balance.RepeatableAugmentationCostGrowth, ownedLevels) : 1.0;

        return augmentation.BaseReputation * balance.AugmentationReputationMultiplier * repeatable;
    }
}
