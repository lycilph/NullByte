using NullByte.Core.Configuration;

namespace NullByte.Core.Formulas;

/// <summary>
/// Provides the game's formula subsystem as a single composition boundary.
///
/// The individual formula classes remain responsible for their own domain;
/// this class only groups them and ensures they are created from the same
/// balance configuration.
/// </summary>
public sealed class FormulaSet
{
    /// <param name="balance">The balance configuration all formulas share.</param>
    /// <param name="modifiers">What the player's augmentations change. Omit it for a player without any.</param>
    public FormulaSet(BalanceConfig balance, IModifierSource? modifiers = null)
    {
        ArgumentNullException.ThrowIfNull(balance);

        modifiers ??= PlayerModifiers.None;

        Skills = new SkillFormulas(balance, modifiers);
        ServerOperations = new ServerOperationFormulas(balance, Skills, modifiers);
        Botnet = new BotnetFormulas(balance, modifiers);
        CloudServers = new CloudServerFormulas(balance);
        Network = new NetworkFormulas(balance);
        Activities = new ActivityFormulas(balance, modifiers);
        Progression = new ProgressionFormulas(balance, modifiers);
    }

    public SkillFormulas Skills { get; }

    public ServerOperationFormulas ServerOperations { get; }

    public BotnetFormulas Botnet { get; }

    public CloudServerFormulas CloudServers { get; }

    public NetworkFormulas Network { get; }

    public ActivityFormulas Activities { get; }

    public ProgressionFormulas Progression { get; }
}
