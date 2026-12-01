using NullByte.Core.Domain;
using NullByte.Core.Formulas;
using NullByte.Core.Randomness;
using NullByte.Core.Time;

namespace NullByte.Core.Services;

/// <summary>
/// Executes asynchronous hack, grow, and weaken operations
/// against servers in the game network.
/// </summary>
/// <remarks>
/// Server actions are intended to be executed on the game thread.
/// Their delays are measured in game time by <see cref="GameScheduler"/>.
/// </remarks>
public sealed class ServerActions
{
    private readonly GameState gameState;
    private readonly GameScheduler scheduler;
    private readonly ServerOperationFormulas formulas;
    private readonly SkillFormulas skills;
    private readonly IRandomSource randomSource;

    public ServerActions(
        GameState gameState,
        GameScheduler scheduler,
        ServerOperationFormulas formulas,
        SkillFormulas skills,
        IRandomSource randomSource)
    {
        this.gameState = gameState
            ?? throw new ArgumentNullException(nameof(gameState));
        this.scheduler = scheduler
            ?? throw new ArgumentNullException(nameof(scheduler));
        this.formulas = formulas
            ?? throw new ArgumentNullException(nameof(formulas));
        this.skills = skills
            ?? throw new ArgumentNullException(nameof(skills));
        this.randomSource = randomSource
            ?? throw new ArgumentNullException(nameof(randomSource));
    }

    /// <summary>
    /// Attempts to steal money from a server.
    /// </summary>
    public async Task<HackResult> HackAsync(
        string hostname,
        int threads = 1,
        CancellationToken cancellationToken = default)
    {
        ValidateThreads(threads);

        var server = ResolveTarget(hostname);

        if (!server.HasRootAccess)
            return HackResult.Failed("Hack failed: root access required.");

        var hackingLevel = skills.CalculateLevel(SkillKind.Hacking, gameState.Player.Skills.GetExperience(SkillKind.Hacking));
        if (hackingLevel < server.RequiredHackingLevel)
            return HackResult.Failed("Hack failed: hacking level too low.");

        var player = gameState.Player;
        var duration = formulas.CalculateHackDuration(player, server);
        await scheduler.DelayAsync(duration, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var hackChance = formulas.CalculateHackChance(player, server);
        var succeeded = randomSource.NextDouble() < hackChance;
        var moneyStolen = 0.0;

        var securityIncrease = formulas.CalculateHackSecurityIncrease(threads);
        var experienceGained = formulas.CalculateHackingExperience(server, threads);

        if (succeeded)
        {
            var requestedAmount = formulas.CalculateHackAmount(player, server, threads);
            moneyStolen = server.RemoveMoney(requestedAmount);
            player.AddMoney(moneyStolen);

            server.IncreaseSecurity(securityIncrease);
            player.Skills.AddExperience(SkillKind.Hacking, experienceGained);
        }
        else
        {
            var failedHackFactor = formulas.GetFailedHackExperienceFactor();
            player.Skills.AddExperience(SkillKind.Hacking, experienceGained * failedHackFactor);
        }

        var result = new HackResult(
            Succeeded: succeeded,
            FailureMessage: succeeded ? string.Empty : "Hack failed. No money was stolen.",
            MoneyStolen: moneyStolen,
            ExperienceGained: experienceGained,
            SecurityIncrease: securityIncrease,
            Duration: duration);

        HackCompleted?.Invoke(server.Hostname, succeeded);
        return result;
    }

    /// <summary>
    /// Increases a server's available money.
    /// </summary>
    public async Task<GrowResult> GrowAsync(
        string hostname,
        int threads = 1,
        CancellationToken cancellationToken = default)
    {
        ValidateThreads(threads);

        var server = ResolveTarget(hostname);

        if (!server.HasRootAccess)
            return GrowResult.Failed("Grow failed: root access required.");

        var player = gameState.Player;
        var duration = formulas.CalculateGrowDuration(player, server);

        await scheduler.DelayAsync(duration, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var requestedAmount = formulas.CalculateGrowthAmount(server, threads);
        var moneyGrown = server.AddMoney(requestedAmount);
        var securityIncrease = formulas.CalculateGrowSecurityIncrease(threads);
        server.IncreaseSecurity(securityIncrease);

        var experienceGained = formulas.CalculateHackingExperience(server, threads);
        player.Skills.AddExperience(SkillKind.Hacking, experienceGained);

        return new GrowResult(
            Succeeded: true,
            FailureMessage: string.Empty,
            MoneyGrown: moneyGrown,
            ExperienceGained: experienceGained,
            SecurityIncrease: securityIncrease,
            Duration: duration);
    }

    /// <summary>
    /// Reduces a server's security level.
    /// </summary>
    public async Task<WeakenResult> WeakenAsync(
        string hostname,
        int threads = 1,
        CancellationToken cancellationToken = default)
    {
        ValidateThreads(threads);

        var server = ResolveTarget(hostname);

        if (!server.HasRootAccess)
            return WeakenResult.Failed("Weaken failed: root access required.");

        var player = gameState.Player;
        var duration = formulas.CalculateWeakenDuration(player, server);

        await scheduler.DelayAsync(duration, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        var requestedDecrease = formulas.CalculateWeakenSecurityDecrease(threads);
        var securityDecrease = server.DecreaseSecurity(requestedDecrease);
        var experienceGained = formulas.CalculateHackingExperience(server, threads);
        player.Skills.AddExperience(SkillKind.Hacking, experienceGained);

        return new WeakenResult(
            Succeeded: true,
            FailureMessage: string.Empty,
            SecurityDecrease: securityDecrease,
            ExperienceGained: experienceGained,
            Duration: duration);
    }

    /// <summary>
    /// Installs a backdoor on a server, after which the player can connect to it directly from anywhere.
    /// Requires the same root access and hacking level as hacking it.
    /// </summary>
    public async Task<BackdoorResult> BackdoorAsync(
        string hostname,
        CancellationToken cancellationToken = default)
    {
        var server = ResolveTarget(hostname);

        if (server.HasBackdoor)
            return BackdoorResult.Failed($"Backdoor failed: {server.Hostname} already has a backdoor.");

        if (!server.HasRootAccess)
            return BackdoorResult.Failed("Backdoor failed: root access required.");

        var player = gameState.Player;
        var hackingLevel = skills.CalculateLevel(SkillKind.Hacking, player.Skills.GetExperience(SkillKind.Hacking));
        if (hackingLevel < server.RequiredHackingLevel)
            return BackdoorResult.Failed("Backdoor failed: hacking level too low.");

        var duration = formulas.CalculateBackdoorDuration(player, server);
        await scheduler.DelayAsync(duration, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        server.InstallBackdoor();
        BackdoorInstalled?.Invoke(server.Hostname);

        return new BackdoorResult(
            Succeeded: true,
            FailureMessage: string.Empty,
            Duration: duration);
    }

    public event Action<string>? RootAccessGained;

    /// <summary>Raised on the game thread when a backdoor has been installed, with the hostname of the server.</summary>
    public event Action<string>? BackdoorInstalled;
    public event Action<string, bool>? HackCompleted;

    public NukeResult Nuke(string hostname)
    {
        var server = ResolveTarget(hostname);

        var hackingLevel = skills.CalculateLevel(SkillKind.Hacking, gameState.Player.Skills.GetExperience(SkillKind.Hacking));

        if (server.HasRootAccess)
            return NukeResult.Failed($"Nuke failed: You already have root access to {hostname}");

        if (!server.TryGainRootAccess(hackingLevel))
            return NukeResult.Failed($"Nuke failed: hacking level too low (required {server.RequiredHackingLevel}, yours {hackingLevel}).");

        RootAccessGained?.Invoke(server.Hostname);
        return NukeResult.Success();
    }

    private Server ResolveTarget(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            throw new ArgumentException("The target hostname cannot be empty.", nameof(hostname));

        return gameState.Network.GetServer(hostname);
    }

    private static void ValidateThreads(int threads)
    {
        if (threads < 1)
            throw new ArgumentOutOfRangeException(nameof(threads), "Thread count must be at least one.");
    }
}