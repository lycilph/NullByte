using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay;

public sealed record EvaluateFactionInvitationsCommand : ICommand<IReadOnlyList<string>>;
public sealed record JoinFactionCommand(string FactionId) : ICommand<string>;

public sealed class EvaluateFactionInvitationsCommandHandler(
    FactionCatalog catalog,
    SkillFormulas skills) : ICommandHandler<EvaluateFactionInvitationsCommand, IReadOnlyList<string>>
{
    public CommandResult<IReadOnlyList<string>> Handle(
        EvaluateFactionInvitationsCommand command,
        GameState state,
        CommandContext context)
    {
        var invited = new List<string>();
        foreach (var faction in catalog.Factions)
        {
            if (state.Factions.IsInvited(faction.Id) || state.Factions.IsJoined(faction.Id))
                continue;
            if (faction.Enemies.Any(state.Factions.IsJoined) || !MeetsRequirements(faction.Requirements, state))
                continue;
            if (state.Factions.Invite(faction.Id))
                invited.Add(faction.Id);
        }

        return CommandResult<IReadOnlyList<string>>.Success(invited);
    }

    private bool MeetsRequirements(FactionRequirements requirements, GameState state)
    {
        if (skills.CalculateLevel(SkillKind.Hacking, state.Player.Skills.GetExperience(SkillKind.Hacking)) < requirements.HackingLevel ||
            state.Player.Money < requirements.Money ||
            state.Augmentations.InstalledCount < requirements.InstalledAugmentations)
            return false;

        foreach (var hostname in requirements.BackdooredServers ?? [])
        {
            if (state.Network.FindByHostname(hostname) is not { HasBackdoor: true })
                return false;
        }

        foreach (var (kind, level) in requirements.SkillLevels ?? new Dictionary<SkillKind, int>())
        {
            if (skills.CalculateLevel(kind, state.Player.Skills.GetExperience(kind)) < level)
                return false;
        }

        foreach (var (company, reputation) in requirements.CompanyReputation ?? new Dictionary<string, double>())
        {
            if (state.Employment.GetReputation(company) < reputation)
                return false;
        }

        return true;
    }
}

public sealed class JoinFactionCommandHandler(FactionCatalog catalog)
    : ICommandHandler<JoinFactionCommand, string>
{
    public CommandResult<string> Handle(JoinFactionCommand command, GameState state, CommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.FactionId) || !catalog.TryGet(command.FactionId, out var faction) || faction is null)
            return CommandResult<string>.Rejected("faction-not-found", "That faction does not exist.");
        if (!state.Factions.IsInvited(faction.Id))
            return CommandResult<string>.Rejected("faction-invitation-required", $"You have not been invited to {faction.Name}.");
        var enemy = faction.Enemies.FirstOrDefault(state.Factions.IsJoined);
        if (enemy is not null)
        {
            var enemyName = catalog.TryGet(enemy, out var enemyFaction) && enemyFaction is not null ? enemyFaction.Name : enemy;
            return CommandResult<string>.Rejected("faction-enemy-membership", $"You cannot join {faction.Name} while you belong to {enemyName}.");
        }
        if (!state.Factions.Join(faction.Id))
            return CommandResult<string>.Rejected("faction-join-rejected", "The faction invitation is no longer available.");

        return CommandResult<string>.Success(faction.Id);
    }
}
