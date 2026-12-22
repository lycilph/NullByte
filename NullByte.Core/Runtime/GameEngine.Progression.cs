using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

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
                case RecordDiscoveryEffect recordDiscovery:
                    var discovery = state.Content.FindDiscovery(recordDiscovery.DiscoveryId)!;
                    if (state.Progression.RecordDiscovery(discovery.Id))
                    {
                        var discoveryText = RenderTemplate(discovery.TextTemplate, command.TriggeringEvent);
                        var discoveryEntry = state.Progression.AddEntry(
                            ProgressionScope.Permanent,
                            discovery.Id,
                            discoveryText);
                        Emit(new DiscoveryRecorded(discovery.Id));
                        Emit(new NarrativeEntryAdded(
                            discoveryEntry.Id,
                            discoveryEntry.DefinitionId,
                            discoveryEntry.Text,
                            discoveryEntry.Scope));
                    }
                    break;
                case QueueDialogueSceneEffect queueDialogue:
                    var dialogue = state.Content.FindDialogueEntry(queueDialogue.EntryId)!;
                    if (state.Progression.QueueDialogueScene(dialogue.Id, dialogue.RootNodeId))
                        Emit(new DialogueSceneQueued(dialogue.Id));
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

    private CommandResult<bool> Handle(ChooseDialogueReplyCommand command, Actor actor)
    {
        if (string.IsNullOrWhiteSpace(command.EntryId))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                "A dialogue entry ID is required.");
        }
        if (string.IsNullOrWhiteSpace(command.ReplyId))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-reply-not-found",
                "A dialogue reply ID is required.");
        }

        var entry = state.Content.FindDialogueEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                $"Dialogue entry '{command.EntryId}' does not exist.");
        }

        var scene = state.Progression.FindQueuedDialogueScene(entry.Id);
        if (scene is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-queued",
                $"Dialogue entry '{entry.Id}' is not queued.");
        }

        var node = ProgressionState.FindNode(entry, scene.NodeId);
        if (node is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-node-not-found",
                $"Dialogue node '{scene.NodeId}' does not exist in '{entry.Id}'.");
        }

        var reply = ProgressionState.FindReply(node, command.ReplyId);
        if (reply is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-reply-not-found",
                $"Dialogue reply '{command.ReplyId}' is not available at node '{node.Id}'.");
        }

        state.Progression.RecordDialogueChoice(entry.Id, node.Id, reply.Id);
        state.Progression.AdvanceDialogueScene(scene, reply.NextNodeId);
        Emit(new DialogueReplyChosen(entry.Id, node.Id, reply.Id, reply.NextNodeId));
        return CommandResult<bool>.Success(true);
    }

    private CommandResult<bool> Handle(CompleteDialogueEntryCommand command, Actor actor)
    {
        if (string.IsNullOrWhiteSpace(command.EntryId))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                "A dialogue entry ID is required.");
        }

        var entry = state.Content.FindDialogueEntry(command.EntryId);
        if (entry is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-entry-not-found",
                $"Dialogue entry '{command.EntryId}' does not exist.");
        }

        var scene = state.Progression.FindQueuedDialogueScene(entry.Id);
        if (scene is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-queued",
                $"Dialogue entry '{entry.Id}' is not queued.");
        }

        var node = ProgressionState.FindNode(entry, scene.NodeId);
        if (node is null)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-node-not-found",
                $"Dialogue node '{scene.NodeId}' does not exist in '{entry.Id}'.");
        }
        if (!node.Replies.IsEmpty)
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-complete",
                $"Dialogue entry '{entry.Id}' still has replies to choose.");
        }

        if (!state.Progression.CompleteDialogueEntry(entry.Id))
        {
            return CommandResult<bool>.Rejected(
                "dialogue-not-queued",
                $"Dialogue entry '{entry.Id}' is not queued.");
        }

        Emit(new DialogueEntryCompleted(entry.Id));
        return CommandResult<bool>.Success(true);
    }

    private JournalGuideView Handle(GetJournalGuideQuery query)
    {
        var entries = state.Content.JournalGuideEntries
            .Where(entry =>
                entry.RequiredUnlockIds.IsDefaultOrEmpty ||
                entry.RequiredUnlockIds.All(state.Progression.IsUnlocked))
            .Select(entry => new JournalGuideEntryView(entry.Id, entry.Title, entry.Content))
            .ToImmutableArray();
        return new JournalGuideView(entries);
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
