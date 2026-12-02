using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Formulas;
using NullByte.Core.Services;
using NullByte.Core.Systems;
using NullByte.Core.World;

namespace NullByte.Core.Tests.Infrastructure;

/// <summary>
/// A world for the faction and augmentation tests, with a small synthetic set of both so the expected values are easy to check.
/// The player starts with $1000 and no skills.
/// </summary>
internal sealed class ProgressionTestWorld
{
    public ProgressionTestWorld(BalanceConfig? balance = null, PlayerModifiers? modifiers = null)
    {
        Balance = balance ?? new BalanceConfig();
        State = InitialGameStateFactory.Create(NarrativeProgressionMode.Freeplay);
        Formulas = new FormulaSet(Balance, modifiers);
        Activities = new ActivityService(State, ActivityTestWorld.Catalog, Formulas.Activities);
        Factions = new FactionService(State, FactionCatalog, Activities, Formulas.Skills, Formulas.Progression);
        Augmentations = new AugmentationService(State, AugmentationCatalog, Formulas.Progression);
        Prestige = new PrestigeService(State, Formulas.Progression);
        ActivitySystem = new ActivitySystem(State, Formulas.Activities, Activities, new ScriptedRandom());
    }

    public BalanceConfig Balance { get; }
    public GameState State { get; }
    public FormulaSet Formulas { get; }
    public ActivityService Activities { get; }
    public FactionService Factions { get; }
    public AugmentationService Augmentations { get; }
    public PrestigeService Prestige { get; }
    public ActivitySystem ActivitySystem { get; }
    public Player Player => State.Player;

    /// <summary>
    /// "alpha" asks for hacking level 10 and a backdoor on n00dles; "beta" asks for $5000 and is alpha's enemy;
    /// "gamma" asks for nothing and has only security work; "delta" asks for 2 installed augmentations.
    /// </summary>
    public static FactionCatalog FactionCatalog { get; } = new(
    [
        new FactionDefinition("alpha", "First.",
            new FactionRequirements(10, ["n00dles"], 0, new Dictionary<SkillKind, int>(), 0, new Dictionary<string, double>()),
            ["beta"], [FactionWorkKind.Hacking, FactionWorkKind.Field]),
        new FactionDefinition("beta", "Second.",
            new FactionRequirements(0, [], 5000, new Dictionary<SkillKind, int>(), 0, new Dictionary<string, double>()),
            ["alpha"], [FactionWorkKind.Field]),
        new FactionDefinition("gamma", "Third.", FactionRequirements.None, [], [FactionWorkKind.Security]),
        new FactionDefinition("delta", "Fourth.",
            new FactionRequirements(0, [], 0, new Dictionary<SkillKind, int>(), 2, new Dictionary<string, double>()),
            [], [FactionWorkKind.Hacking])
    ]);

    /// <summary>
    /// "boost" (alpha, 1000 / 100 rep) makes hacking 1.5 times; "boost-two" (alpha, needs boost);
    /// "gamma-only" (gamma); "flux" is repeatable.
    /// </summary>
    public static AugmentationCatalog AugmentationCatalog { get; } = new(
    [
        new AugmentationDefinition("boost", "Better hacking.", ["alpha"], 1000, 100, [],
            new Dictionary<ModifierKind, double> { [ModifierKind.HackingSkill] = 1.5 }),
        new AugmentationDefinition("boost-two", "Even better hacking.", ["alpha"], 2000, 200, ["boost"],
            new Dictionary<ModifierKind, double> { [ModifierKind.HackingSkill] = 1.2, [ModifierKind.HackingMoney] = 2.0 }),
        new AugmentationDefinition("gamma-only", "Only from gamma.", ["gamma"], 500, 50, [],
            new Dictionary<ModifierKind, double> { [ModifierKind.JobSalary] = 1.1 }),
        new AugmentationDefinition("flux", "Gets better.", [], 100, 10, [],
            new Dictionary<ModifierKind, double> { [ModifierKind.HackingSkill] = 1.1 }, Repeatable: true)
    ]);

    public void GiveHackingLevel(int level)
    {
        var needed = Formulas.Skills.CalculateExperienceForLevel(SkillKind.Hacking, level);

        Player.Skills.AddExperience(SkillKind.Hacking, Math.Max(0, needed - Player.Skills.GetExperience(SkillKind.Hacking)));
    }

    public void BackdoorN00dles() => State.Network.GetServer("n00dles").InstallBackdoor();

    /// <summary>Gets invited by alpha and joins it.</summary>
    public void JoinAlpha()
    {
        GiveHackingLevel(10);
        BackdoorN00dles();
        Factions.UpdateInvitations();
        Assert.True(Factions.Join("alpha").Succeeded);
    }
}
