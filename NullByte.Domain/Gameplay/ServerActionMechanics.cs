using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Domain.Gameplay;

/// <summary>Applies completed server actions to the authoritative player and server.</summary>
public sealed class ServerActionMechanics
{
    private readonly ServerOperationFormulas formulas;
    private readonly Func<double> random;

    public ServerActionMechanics(ServerOperationFormulas formulas, Func<double> random)
    {
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
        this.random = random ?? throw new ArgumentNullException(nameof(random));
    }

    public ServerHackOutcome Hack(Player player, Server server, int threads = 1, bool guaranteeSuccess = false)
    {
        Validate(player, server, threads);
        if (formulas.GetHackingLevel(player) < server.RequiredHackingLevel)
            throw new InvalidOperationException("The player's hacking level is too low.");

        var roll = random();
        if (!double.IsFinite(roll) || roll is < 0 or >= 1)
            throw new InvalidOperationException("The random source must return a value in [0, 1).");
        var chance = formulas.CalculateHackChance(player, server);
        var experience = formulas.CalculateHackingExperience(server, threads);
        if (roll >= chance && !guaranteeSuccess)
        {
            var failedExperience = experience * formulas.FailedHackExperienceFactor;
            player.Skills.AddExperience(SkillKind.Hacking, failedExperience);
            return new ServerHackOutcome(false, 0, failedExperience, 0);
        }

        var stolen = server.RemoveMoney(formulas.CalculateHackAmount(player, server, threads));
        player.AddMoney(stolen);
        var security = formulas.CalculateHackSecurityIncrease(threads);
        server.IncreaseSecurity(security);
        player.Skills.AddExperience(SkillKind.Hacking, experience);
        return new ServerHackOutcome(true, stolen, experience, security);
    }

    public GrowOutcome Grow(Player player, Server server, int threads = 1)
    {
        Validate(player, server, threads);
        var grown = server.AddMoney(formulas.CalculateGrowthAmount(server, threads));
        var security = formulas.CalculateGrowSecurityIncrease(threads);
        server.IncreaseSecurity(security);
        var experience = formulas.CalculateHackingExperience(server, threads);
        player.Skills.AddExperience(SkillKind.Hacking, experience);
        return new GrowOutcome(grown, experience, security);
    }

    public WeakenOutcome Weaken(Player player, Server server, int threads = 1)
    {
        Validate(player, server, threads);
        var reduced = server.DecreaseSecurity(formulas.CalculateWeakenSecurityDecrease(threads));
        var experience = formulas.CalculateHackingExperience(server, threads);
        player.Skills.AddExperience(SkillKind.Hacking, experience);
        return new WeakenOutcome(reduced, experience);
    }

    public BackdoorOutcome Backdoor(Player player, Server server)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(server);
        if (server.HasBackdoor) throw new InvalidOperationException("The server already has a backdoor.");
        if (!server.HasRootAccess) throw new InvalidOperationException("Root access is required.");
        if (formulas.GetHackingLevel(player) < server.RequiredHackingLevel)
            throw new InvalidOperationException("The player's hacking level is too low.");
        server.InstallBackdoor();
        return new BackdoorOutcome();
    }

    private static void Validate(Player player, Server server, int threads)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(server);
        if (threads < 1) throw new ArgumentOutOfRangeException(nameof(threads));
        if (!server.HasRootAccess) throw new InvalidOperationException("Root access is required.");
    }
}
