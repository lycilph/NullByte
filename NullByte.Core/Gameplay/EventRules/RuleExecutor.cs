using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.EventRules;

internal static class RuleExecutor
{
    public static CommandResult<bool> ValidateEffects(IGameCommandContext context, EventRule rule)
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
                    if (context.Content.FindNarrativeEntry(logEntry.EntryId) is null)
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
                    if (context.Content.FindDiscovery(recordDiscovery.DiscoveryId) is null)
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
                    if (context.Content.FindDialogueEntry(queueDialogue.EntryId) is null)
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
        IGameCommandContext context,
        EventRule rule,
        GameEvent triggeringEvent)
    {
        foreach (var effect in rule.Effects)
        {
            switch (effect)
            {
                case GrantUnlockEffect grantUnlock:
                    var wasUnlocked = context.Chronicle.IsUnlocked(grantUnlock.UnlockId);
                    context.Chronicle.Grant(rule.Lifetime, grantUnlock.UnlockId);
                    if (!wasUnlocked)
                        context.Emit(new UnlockGranted(grantUnlock.UnlockId, rule.Lifetime));
                    break;
                case LogEntryEffect logEntry:
                    var definition = context.Content.FindNarrativeEntry(logEntry.EntryId)!;
                    var text = RenderTemplate(definition.TextTemplate, triggeringEvent);
                    var entry = context.Chronicle.AddEntry(rule.Lifetime, definition.Id, text);
                    context.Emit(new NarrativeEntryAdded(entry.Id, entry.DefinitionId, entry.Text, entry.Lifetime));
                    break;
                case RecordDiscoveryEffect recordDiscovery:
                    var discovery = context.Content.FindDiscovery(recordDiscovery.DiscoveryId)!;
                    if (context.Chronicle.RecordDiscovery(discovery.Id))
                    {
                        var discoveryText = RenderTemplate(discovery.TextTemplate, triggeringEvent);
                        var discoveryEntry = context.Chronicle.AddEntry(
                            Lifetime.Permanent,
                            discovery.Id,
                            discoveryText);
                        context.Emit(new DiscoveryRecorded(discovery.Id));
                        context.Emit(new NarrativeEntryAdded(
                            discoveryEntry.Id,
                            discoveryEntry.DefinitionId,
                            discoveryEntry.Text,
                            discoveryEntry.Lifetime));
                    }
                    break;
                case QueueDialogueSceneEffect queueDialogue:
                    var dialogue = context.Content.FindDialogueEntry(queueDialogue.EntryId)!;
                    if (context.Chronicle.QueueDialogueScene(dialogue.Id, dialogue.RootNodeId))
                        context.Emit(new DialogueSceneQueued(dialogue.Id));
                    break;
                case EvaluateFactionInvitationsEffect:
                    foreach (var factionId in context.Factions.InviteEligible(RequirementRules.From(context)))
                        context.Emit(new FactionInvited(factionId));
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
