using DebuggerDisplayAttribute = System.Diagnostics.DebuggerDisplayAttribute;

using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Formulas;

namespace NullByte.Core.Services;

/// <summary>One condition for an invitation, and whether the player meets it.</summary>
/// <param name="Description">The condition, e.g. <c>hacking level 50</c>.</param>
/// <param name="Met">Whether the player meets it now.</param>
public sealed record FactionRequirementStatus(string Description, bool Met);

/// <summary>
/// Works out who invites the player, lets them join a faction, work for it and donate to it.
/// </summary>
/// <remarks>
/// Like the other services this is intended to be used on the game thread.
/// </remarks>
[DebuggerDisplay("Invited: {State.Invited.Count}, Joined: {State.Joined.Count}")]
public sealed class FactionService
{
    private readonly GameState gameState;
    private readonly FactionCatalog catalog;
    private readonly ActivityService activities;
    private readonly SkillFormulas skills;
    private readonly ProgressionFormulas progression;

    public FactionService(
        GameState gameState,
        FactionCatalog catalog,
        ActivityService activities,
        SkillFormulas skills,
        ProgressionFormulas progression)
    {
        this.gameState = gameState ?? throw new ArgumentNullException(nameof(gameState));
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.activities = activities ?? throw new ArgumentNullException(nameof(activities));
        this.skills = skills ?? throw new ArgumentNullException(nameof(skills));
        this.progression = progression ?? throw new ArgumentNullException(nameof(progression));
    }

    /// <summary>Raised on the game thread when a faction invites the player. Handlers must not throw.</summary>
    public event Action<string>? InvitationReceived;

    /// <summary>Raised on the game thread when the player joins a faction. Handlers must not throw.</summary>
    public event Action<string>? FactionJoined;

    public FactionCatalog Catalog => catalog;

    public FactionState State => gameState.Factions;

    /// <summary>Gets the reputation with a faction, earned in this run.</summary>
    public double GetReputation(string faction) => State.GetReputation(faction);

    /// <summary>Gets the favor with a faction, kept from earlier runs.</summary>
    public double GetFavor(string faction) => State.GetFavor(faction);

    /// <summary>Gets whether a faction takes donations from the player now.</summary>
    public bool CanDonateTo(string faction) => progression.CanDonate(State.GetFavor(faction));

    /// <summary>
    /// Gets whether a faction cannot be joined, because the player is a member of one of its enemies.
    /// </summary>
    public bool IsBlocked(FactionDefinition faction)
    {
        ArgumentNullException.ThrowIfNull(faction);

        foreach (var joined in State.Joined)
        {
            if (faction.Enemies.Contains(joined, StringComparer.OrdinalIgnoreCase))
                return true;

            if (catalog.TryGet(joined, out var other) && other.Enemies.Contains(faction.Name, StringComparer.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>Lists the conditions for an invitation, and which of them the player meets.</summary>
    public IReadOnlyList<FactionRequirementStatus> GetRequirementStatus(FactionDefinition faction)
    {
        ArgumentNullException.ThrowIfNull(faction);

        var requirements = faction.Requirements;
        var status = new List<FactionRequirementStatus>();

        if (requirements.HackingLevel > 0)
            status.Add(new($"hacking level {requirements.HackingLevel}", GetLevel(SkillKind.Hacking) >= requirements.HackingLevel));

        foreach (var (skill, level) in requirements.SkillLevels.OrderBy(entry => entry.Key))
            status.Add(new($"{skill.ToString().ToLowerInvariant()} level {level}", GetLevel(skill) >= level));

        foreach (var hostname in requirements.BackdooredServers)
        {
            var backdoored = gameState.Network.TryGetServer(hostname, out var server) && server.HasBackdoor;
            status.Add(new($"backdoor on {hostname}", backdoored));
        }

        if (requirements.Money > 0)
            status.Add(new($"${requirements.Money:N0}", gameState.Player.Money >= requirements.Money));

        if (requirements.InstalledAugmentations > 0)
            status.Add(new($"{requirements.InstalledAugmentations} augmentations installed", gameState.Augmentations.InstalledCount >= requirements.InstalledAugmentations));

        foreach (var (company, reputation) in requirements.CompanyReputation.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            status.Add(new($"reputation {reputation:N0} at {company}", gameState.Employment.GetReputation(company) >= reputation));

        return status;
    }

    /// <summary>Gets whether the player meets every condition for an invitation.</summary>
    public bool MeetsRequirements(FactionDefinition faction) => GetRequirementStatus(faction).All(status => status.Met);

    /// <summary>
    /// Invites the player to every faction whose conditions they now meet, and that they have not
    /// joined, been invited by or been shut out of by an enemy.
    /// </summary>
    /// <returns>The factions that invited the player just now.</returns>
    public IReadOnlyList<string> UpdateInvitations()
    {
        var invited = new List<string>();

        foreach (var faction in catalog.Factions)
        {
            if (State.IsJoined(faction.Name) || State.IsInvited(faction.Name))
                continue;

            if (IsBlocked(faction) || !MeetsRequirements(faction))
                continue;

            if (State.Invite(faction.Name))
                invited.Add(faction.Name);
        }

        foreach (var name in invited)
            InvitationReceived?.Invoke(name);

        return invited;
    }

    /// <summary>Joins a faction that has invited the player. Its enemies can no longer be joined, and their invitations are withdrawn.</summary>
    public ProgressionActionResult Join(string factionName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionName);

        if (!catalog.TryGet(factionName, out var faction))
            return ProgressionActionResult.Failed($"Unknown faction '{factionName}'. Available: {string.Join(", ", catalog.Factions.Select(f => f.Name))}.");

        if (State.IsJoined(faction.Name))
            return ProgressionActionResult.Failed($"You are already a member of {faction.Name}.");

        if (!State.IsInvited(faction.Name))
            return ProgressionActionResult.Failed($"{faction.Name} has not invited you.");

        if (IsBlocked(faction))
            return ProgressionActionResult.Failed($"You cannot join {faction.Name}: you are a member of one of its enemies.");

        State.Join(faction.Name);

        // Joining one faction closes the door on its enemies.
        foreach (var other in catalog.Factions)
        {
            if (IsEnemy(faction, other))
                State.Uninvite(other.Name);
        }

        FactionJoined?.Invoke(faction.Name);

        return ProgressionActionResult.Ok($"You have joined {faction.Name}.");
    }

    /// <summary>Starts working for a faction the player has joined.</summary>
    public ActivityStartResult StartWork(string factionName, FactionWorkKind kind, ActivityMode mode = ActivityMode.Focused)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionName);

        if (!catalog.TryGet(factionName, out var faction))
            return ActivityStartResult.Failed($"Unknown faction '{factionName}'. Available: {string.Join(", ", catalog.Factions.Select(f => f.Name))}.");

        if (!State.IsJoined(faction.Name))
            return ActivityStartResult.Failed($"You are not a member of {faction.Name}.");

        if (!faction.WorkKinds.Contains(kind))
        {
            var offered = string.Join(", ", faction.WorkKinds.Select(k => k.ToString().ToLowerInvariant()));
            return ActivityStartResult.Failed($"{faction.Name} has no {kind.ToString().ToLowerInvariant()} work. It offers: {offered}.");
        }

        return activities.Begin(new FactionWorkActivity(faction, kind, State.GetFavor(faction.Name), mode));
    }

    /// <summary>Gives money to a faction, for reputation. Needs enough favor with it.</summary>
    public ProgressionActionResult Donate(string factionName, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionName);

        if (!catalog.TryGet(factionName, out var faction))
            return ProgressionActionResult.Failed($"Unknown faction '{factionName}'. Available: {string.Join(", ", catalog.Factions.Select(f => f.Name))}.");

        if (!State.IsJoined(faction.Name))
            return ProgressionActionResult.Failed($"You are not a member of {faction.Name}.");

        if (!double.IsFinite(amount) || amount <= 0)
            return ProgressionActionResult.Failed("The amount must be more than zero.");

        var favor = State.GetFavor(faction.Name);

        if (!progression.CanDonate(favor))
            return ProgressionActionResult.Failed($"{faction.Name} does not take donations until you have more favor with it (you have {favor:N0}).");

        if (!gameState.Player.TrySpendMoney(amount))
            return ProgressionActionResult.Failed($"You do not have ${amount:N2}.");

        var reputation = progression.CalculateDonationReputation(amount);
        State.AddReputation(faction.Name, reputation);

        return ProgressionActionResult.Ok($"You gave ${amount:N2} to {faction.Name} and gained {reputation:N2} reputation.");
    }

    private static bool IsEnemy(FactionDefinition faction, FactionDefinition other)
        => faction.Enemies.Contains(other.Name, StringComparer.OrdinalIgnoreCase)
           || other.Enemies.Contains(faction.Name, StringComparer.OrdinalIgnoreCase);

    private int GetLevel(SkillKind skill) => skills.CalculateLevel(skill, gameState.Player.Skills.GetExperience(skill));
}
