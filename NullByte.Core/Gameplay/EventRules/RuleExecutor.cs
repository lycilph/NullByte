using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.EventRules;

internal static class RuleExecutor
{
    public static CommandResult<bool> ValidateEffects(GameState state, EventRule rule)
    {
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
                case RecordDiscoveryEffect recordDiscovery:
                    if (string.IsNullOrWhiteSpace(recordDiscovery.DiscoveryId))
                    {
                        return CommandResult<bool>.Rejected(
                            "invalid-discovery-id",
                            "A non-empty discovery ID is required.");
                    }
                    if (state.Content.FindDiscovery(recordDiscovery.DiscoveryId) is null)
                    {
                        return CommandResult<bool>.Rejected(
                            "discovery-not-found",
                            $"Discovery '{recordDiscovery.DiscoveryId}' does not exist.");
                    }
                    break;
                case QueueDialogueSceneEffect queueDialogue:
                    if (string.IsNullOrWhiteSpace(queueDialogue.EntryId))
                    {
                        return CommandResult<bool>.Rejected(
                            "invalid-dialogue-entry-id",
                            "A non-empty dialogue entry ID is required.");
                    }
                    if (state.Content.FindDialogueEntry(queueDialogue.EntryId) is null)
                    {
                        return CommandResult<bool>.Rejected(
                            "dialogue-entry-not-found",
                            $"Dialogue entry '{queueDialogue.EntryId}' does not exist.");
                    }
                    break;
                case EvaluateFactionInvitationsEffect:
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported rule effect '{effect.GetType().Name}'.");
            }
        }

        return CommandResult<bool>.Success(true);
    }

    public static void ApplyEffects(
        GameState state,
        EventRule rule,
        GameEvent triggeringEvent,
        Action<GameEvent> emit)
    {
        foreach (var effect in rule.Effects)
        {
            switch (effect)
            {
                case GrantUnlockEffect grantUnlock:
                    var wasUnlocked = state.Chronicle.IsUnlocked(grantUnlock.UnlockId);
                    state.Chronicle.Grant(rule.Lifetime, grantUnlock.UnlockId);
                    if (!wasUnlocked)
                        emit(new UnlockGranted(grantUnlock.UnlockId, rule.Lifetime));
                    break;
                case LogEntryEffect logEntry:
                    var definition = state.Content.FindNarrativeEntry(logEntry.EntryId)!;
                    var text = RenderTemplate(definition.TextTemplate, triggeringEvent);
                    var entry = state.Chronicle.AddEntry(rule.Lifetime, definition.Id, text);
                    emit(new NarrativeEntryAdded(entry.Id, entry.DefinitionId, entry.Text, entry.Lifetime));
                    break;
                case RecordDiscoveryEffect recordDiscovery:
                    var discovery = state.Content.FindDiscovery(recordDiscovery.DiscoveryId)!;
                    if (state.Chronicle.RecordDiscovery(discovery.Id))
                    {
                        var discoveryText = RenderTemplate(discovery.TextTemplate, triggeringEvent);
                        var discoveryEntry = state.Chronicle.AddEntry(
                            Lifetime.Permanent,
                            discovery.Id,
                            discoveryText);
                        emit(new DiscoveryRecorded(discovery.Id));
                        emit(new NarrativeEntryAdded(
                            discoveryEntry.Id,
                            discoveryEntry.DefinitionId,
                            discoveryEntry.Text,
                            discoveryEntry.Lifetime));
                    }
                    break;
                case QueueDialogueSceneEffect queueDialogue:
                    var dialogue = state.Content.FindDialogueEntry(queueDialogue.EntryId)!;
                    if (state.Chronicle.QueueDialogueScene(dialogue.Id, dialogue.RootNodeId))
                        emit(new DialogueSceneQueued(dialogue.Id));
                    break;
                case EvaluateFactionInvitationsEffect:
                    foreach (var factionId in state.Factions.InviteEligible(state))
                        emit(new FactionInvited(factionId));
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported rule effect '{effect.GetType().Name}'.");
            }
        }
    }

    private static string RenderTemplate(string template, GameEvent triggeringEvent) => triggeringEvent switch
    {
        HackCompleted hack => template.Replace("{TargetHostname}", hack.TargetHostname, StringComparison.Ordinal),
        FileRead file => template
            .Replace("{TargetHostname}", file.Hostname, StringComparison.Ordinal)
            .Replace("{Hostname}", file.Hostname, StringComparison.Ordinal)
            .Replace("{Path}", file.Path, StringComparison.Ordinal),
        _ => template
    };
}
