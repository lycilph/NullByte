using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<string> Handle(JoinFactionCommand command, Actor actor)
    {
        if (string.IsNullOrWhiteSpace(command.FactionId))
            return CommandResult<string>.Rejected("faction-not-found", "That faction does not exist.");

        var faction = state.Content.FindFaction(command.FactionId);
        if (faction is null)
            return CommandResult<string>.Rejected("faction-not-found", "That faction does not exist.");
        if (state.Factions.IsJoined(faction.Id))
            return CommandResult<string>.Rejected("faction-already-joined", $"You are already a member of {faction.Name}.");
        if (!state.Factions.IsInvited(faction.Id))
            return CommandResult<string>.Rejected("faction-invitation-required", $"You have not been invited to {faction.Name}.");
        if (FactionRules.IsBlockedByEnemy(state, faction))
        {
            var enemyId = faction.Enemies.First(state.Factions.IsJoined);
            var enemyName = state.Content.FindFaction(enemyId)?.Name ?? enemyId;
            return CommandResult<string>.Rejected(
                "faction-enemy-membership",
                $"You cannot join {faction.Name} while you belong to {enemyName}.");
        }

        if (!state.Factions.Join(faction.Id))
            return CommandResult<string>.Rejected("faction-join-rejected", "The faction invitation is no longer available.");

        Emit(new FactionJoined(faction.Id));
        return CommandResult<string>.Success(faction.Id);
    }

    private CommandResult<FactionWorkStartResult> Handle(StartFactionWorkCommand command, Actor actor)
    {
        if (state.Activities.IsActive)
        {
            return CommandResult<FactionWorkStartResult>.Rejected(
                "activity-already-running",
                $"Stop the current {state.Activities.Kind.ToString().ToLowerInvariant()} before starting another activity.");
        }

        if (!Enum.IsDefined(command.Mode))
            return CommandResult<FactionWorkStartResult>.Rejected("activity-invalid", "That activity request is invalid.");
        if (!Enum.IsDefined(command.WorkKind) || command.WorkKind != FactionWorkKind.Hacking)
        {
            return CommandResult<FactionWorkStartResult>.Rejected(
                "faction-work-unavailable",
                "Only hacking faction work is available.");
        }

        if (string.IsNullOrWhiteSpace(command.FactionId))
            return CommandResult<FactionWorkStartResult>.Rejected("faction-not-found", "That faction does not exist.");
        var faction = state.Content.FindFaction(command.FactionId);
        if (faction is null)
            return CommandResult<FactionWorkStartResult>.Rejected("faction-not-found", "That faction does not exist.");
        if (!state.Factions.IsJoined(faction.Id))
        {
            return CommandResult<FactionWorkStartResult>.Rejected(
                "faction-membership-required",
                $"You are not a member of {faction.Name}.");
        }
        if (faction.WorkKinds.IsDefaultOrEmpty || !faction.WorkKinds.Contains(command.WorkKind))
        {
            return CommandResult<FactionWorkStartResult>.Rejected(
                "faction-work-unavailable",
                $"{faction.Name} does not offer {command.WorkKind.ToString().ToLowerInvariant()} work.");
        }

        state.Activities.StartFactionWork(faction.Id, command.WorkKind, command.Mode);
        Emit(new ActivityStarted(
            ActivityKind.FactionWork,
            string.Empty,
            string.Empty,
            command.Mode,
            faction.Id,
            command.WorkKind));
        return CommandResult<FactionWorkStartResult>.Success(
            new FactionWorkStartResult(faction.Id, command.WorkKind, command.Mode));
    }

    private FactionsView Handle(GetFactionsQuery query)
    {
        var factions = state.Content.Factions
            .Select(faction => new FactionStandingView(
                faction.Id,
                faction.Name,
                faction.Description,
                state.Factions.IsInvited(faction.Id),
                state.Factions.IsJoined(faction.Id),
                state.Factions.GetReputation(faction.Id),
                state.Factions.GetFavor(faction.Id),
                FactionRules.IsBlockedByEnemy(state, faction),
                FormatRequirements(faction),
                faction.WorkKinds.IsDefault ? [] : faction.WorkKinds,
                faction.Enemies.IsDefault ? [] : faction.Enemies))
            .ToImmutableArray();
        return new FactionsView(factions);
    }

    private static string FormatRequirements(Content.FactionDefinition faction)
    {
        var requirements = faction.Requirements;
        var items = new List<string>();
        if (requirements.HackingLevel > 0)
            items.Add(string.Create(CultureInfo.InvariantCulture, $"Hacking level {requirements.HackingLevel}"));
        if (requirements.Money > 0m)
            items.Add(string.Create(CultureInfo.InvariantCulture, $"${requirements.Money:N0}"));
        if (requirements.InstalledAugmentations > 0)
        {
            items.Add(string.Create(
                CultureInfo.InvariantCulture,
                $"{requirements.InstalledAugmentations} installed augmentation(s)"));
        }
        return items.Count == 0 ? "No additional requirements" : string.Join(", ", items);
    }
}
