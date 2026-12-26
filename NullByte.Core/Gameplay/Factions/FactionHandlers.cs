using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Factions;

internal static class FactionHandlers
{
    public static CommandResult<string> Handle(JoinFactionCommand command, Actor actor, IGameCommandContext context)
    {
        if (string.IsNullOrWhiteSpace(command.FactionId))
            return CommandResult<string>.Rejected("faction-not-found", "That faction does not exist.");

        var faction = context.Content.FindFaction(command.FactionId);
        if (faction is null)
            return CommandResult<string>.Rejected("faction-not-found", "That faction does not exist.");
        if (context.Factions.IsJoined(faction.Id))
            return CommandResult<string>.Rejected("faction-already-joined", $"You are already a member of {faction.Name}.");
        if (!context.Factions.IsInvited(faction.Id))
            return CommandResult<string>.Rejected("faction-invitation-required", $"You have not been invited to {faction.Name}.");
        if (context.Factions.IsBlockedByEnemy(faction))
        {
            var enemyId = faction.Enemies.First(context.Factions.IsJoined);
            var enemyName = context.Content.FindFaction(enemyId)?.Name ?? enemyId;
            return CommandResult<string>.Rejected(
                "faction-enemy-membership",
                $"You cannot join {faction.Name} while you belong to {enemyName}.");
        }

        if (!context.Factions.Join(faction.Id))
            return CommandResult<string>.Rejected("faction-join-rejected", "The faction invitation is no longer available.");

        context.Emit(new FactionJoined(faction.Id));
        return CommandResult<string>.Success(faction.Id);
    }

    public static CommandResult<FactionWorkStartResult> Handle(
        StartFactionWorkCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (ActivityOperations.ValidateStart<FactionWorkStartResult>(context, command.Mode) is { } rejection)
            return rejection;

        if (string.IsNullOrWhiteSpace(command.FactionId))
            return CommandResult<FactionWorkStartResult>.Rejected("faction-not-found", "That faction does not exist.");
        var faction = context.Content.FindFaction(command.FactionId);
        if (faction is null)
            return CommandResult<FactionWorkStartResult>.Rejected("faction-not-found", "That faction does not exist.");
        if (!context.Factions.IsJoined(faction.Id))
        {
            return CommandResult<FactionWorkStartResult>.Rejected(
                "faction-membership-required",
                $"You are not a member of {faction.Name}.");
        }

        var offered = faction.WorkKinds.IsDefault
            ? ImmutableArray<FactionWorkKind>.Empty
            : faction.WorkKinds;
        FactionWorkKind workKind;
        if (command.WorkKind is { } requested)
        {
            if (!Enum.IsDefined(requested) || !offered.Contains(requested))
            {
                return CommandResult<FactionWorkStartResult>.Rejected(
                    "faction-work-unavailable",
                    $"{faction.Name} does not offer {requested.ToString().ToLowerInvariant()} work.");
            }
            workKind = requested;
        }
        else if (offered.Contains(FactionWorkKind.Hacking))
        {
            workKind = FactionWorkKind.Hacking;
        }
        else if (offered.Length > 0)
        {
            workKind = offered[0];
        }
        else
        {
            return CommandResult<FactionWorkStartResult>.Rejected(
                "faction-work-unavailable",
                $"{faction.Name} does not offer any work.");
        }

        ActivityOperations.Start(
            context,
            new ActivityTarget.FactionWork(faction.Id, workKind),
            command.Mode);
        return CommandResult<FactionWorkStartResult>.Success(
            new FactionWorkStartResult(faction.Id, workKind, command.Mode));
    }

    public static FactionsQueryResult Handle(GetFactionsQuery query, IGameQueryContext context)
    {
        var factions = context.Content.Factions
            .Select(faction => new FactionStandingQueryResult(
                faction.Id,
                faction.Name,
                faction.Description,
                context.Factions.IsInvited(faction.Id),
                context.Factions.IsJoined(faction.Id),
                context.Factions.GetReputation(faction.Id),
                context.Factions.GetFavor(faction.Id),
                context.Factions.IsBlockedByEnemy(faction),
                RequirementRules.Format(context.Content, faction.Requirements),
                faction.WorkKinds.IsDefault ? [] : faction.WorkKinds,
                faction.Enemies.IsDefault ? [] : faction.Enemies))
            .ToImmutableArray();
        return new FactionsQueryResult(factions);
    }
}
