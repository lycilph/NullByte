using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Progression;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<bool> Handle(ApplyRuleCommand command, Actor actor)
    {
        if (command.TriggeringEvent is null)
            return CommandResult<bool>.Rejected("invalid-triggering-event", "A triggering event is required.");

        var rule = ProgressionRules.Find(command.RuleId);
        if (rule is null)
            return CommandResult<bool>.Rejected("rule-not-found", $"Rule '{command.RuleId}' does not exist.");

        if (!rule.Repeatable && state.Progression.IsCompleted(rule.Scope, rule.Id))
            return CommandResult<bool>.Success(false);
        if (rule.CanApply is not null && !rule.CanApply(state))
            return CommandResult<bool>.Success(false);
        if (rule.Repeatable && FactionRules.GetEligibleInvitations(state).IsEmpty)
            return CommandResult<bool>.Success(false);

        foreach (var effect in rule.Effects)
        {
            switch (effect)
            {
                case GrantUnlockEffect grantUnlock:
                    if (string.IsNullOrWhiteSpace(grantUnlock.UnlockId))
                    {
                        return CommandResult<bool>.Rejected(
                            "invalid-unlock-id",
                            "A non-empty unlock ID is required.");
                    }
                    break;
                case LogEntryEffect logEntry:
                    if (state.Content.FindNarrativeEntry(logEntry.EntryId) is null)
                    {
                        return CommandResult<bool>.Rejected(
                            "narrative-entry-not-found",
                            $"Narrative entry '{logEntry.EntryId}' does not exist.");
                    }
                    break;
                case EvaluateFactionInvitationsEffect:
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported rule effect '{effect.GetType().Name}'.");
            }
        }

        if (!rule.Repeatable)
            state.Progression.Complete(rule.Scope, rule.Id);
        Emit(new RuleApplied(rule.Id, rule.Scope));
        foreach (var effect in rule.Effects)
        {
            switch (effect)
            {
                case GrantUnlockEffect grantUnlock:
                    var wasUnlocked = state.Progression.IsUnlocked(grantUnlock.UnlockId);
                    state.Progression.Grant(rule.Scope, grantUnlock.UnlockId);
                    if (!wasUnlocked)
                        Emit(new UnlockGranted(grantUnlock.UnlockId, rule.Scope));
                    break;
                case LogEntryEffect logEntry:
                    var definition = state.Content.FindNarrativeEntry(logEntry.EntryId)!;
                    var text = RenderTemplate(definition.TextTemplate, command.TriggeringEvent);
                    var entry = state.Progression.AddEntry(rule.Scope, definition.Id, text);
                    Emit(new NarrativeEntryAdded(entry.Id, entry.DefinitionId, entry.Text, entry.Scope));
                    break;
                case EvaluateFactionInvitationsEffect:
                    foreach (var factionId in FactionRules.InviteEligible(state))
                        Emit(new FactionInvited(factionId));
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported rule effect '{effect.GetType().Name}'.");
            }
        }

        return CommandResult<bool>.Success(true);
    }

    private CommandResult<bool> Handle(MarkNarrativeSeenCommand command, Actor actor)
    {
        var entry = state.Progression.FindEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "narrative-entry-not-found",
                $"Narrative entry {command.EntryId} does not exist.");
        }

        entry.Seen = true;
        return CommandResult<bool>.Success(true);
    }

    private static string RenderTemplate(string template, GameEvent triggeringEvent) =>
        triggeringEvent is HackCompleted hack
            ? template.Replace("{TargetHostname}", hack.TargetHostname, StringComparison.Ordinal)
            : template;
}
