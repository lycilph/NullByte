using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal static class GameProjection
{
    public static GameView Create(GameState state)
    {
        var modifiers = state.GetAugmentationModifiers();
        var skillViews = SkillViews.Create(state.Balance, state.Player, modifiers);
        var hacking = skillViews.First(skill => skill.Id == SkillIds.Hacking);
        var player = new PlayerView(
            state.Player.Money,
            state.Network.Get(state.Player.CurrentServerId).Hostname,
            state.Network.Get(state.Player.HomeServerId).Hostname,
            state.Player.CurrentDirectory,
            hacking.Level,
            hacking.Experience,
            hacking.LevelStartExperience,
            hacking.ExperienceForNextLevel,
            state.Player.DiscoveredServers.Count,
            skillViews,
            state.Network.Get(state.Player.CurrentServerId).HasRootAccess);

        var operations = state.Operations.Active
            .Select(operation => new OperationView(
                operation.Id,
                OperationNames.Get(operation.Type),
                operation.GetTargetHostname(state.Network),
                operation.Threads,
                operation.Owner,
                operation.Elapsed,
                operation.Duration,
                operation.Progress))
            .ToImmutableArray();

        var narrativeEntries = state.Chronicle.Entries
            .Select(entry => new NarrativeEntryView(
                entry.Id,
                entry.DefinitionId,
                entry.Text,
                entry.Lifetime,
                entry.Seen))
            .ToImmutableArray();

        var queuedDialogueScenes = state.Chronicle.QueuedDialogueScenes
            .Select(scene =>
            {
                var entry = state.Content.FindDialogueEntry(scene.EntryId);
                var node = entry is null ? null : Gameplay.Chronicle.ChronicleState.FindNode(entry, scene.NodeId);
                if (entry is null || node is null)
                    throw new InvalidOperationException($"Queued dialogue scene '{scene.EntryId}' references missing content.");
                var replies = node.Replies
                    .Select(reply => new DialogueReplyView(reply.Id, reply.Text))
                    .ToImmutableArray();
                return new DialogueSceneView(
                    entry.Id,
                    entry.Title,
                    node.Id,
                    node.Text,
                    replies,
                    replies.IsEmpty);
            })
            .ToImmutableArray();

        var unlocks = new UnlocksView(
            state.Chronicle.EffectiveUnlocks,
            state.Content.Unlocks
                .Select(unlock => new UnlockView(
                    unlock.Id,
                    unlock.Name,
                    unlock.Description,
                    state.Chronicle.IsUnlocked(unlock.Id)))
                .ToImmutableArray());
        var newDialogueEntryCount = DialogueRuntime
            .GetEntries(state.Content, state.Chronicle, state.Programs, state.Mode)
            .Count(entry => !entry.IsCompleted);
        var narrative = new NarrativeView(
            narrativeEntries,
            queuedDialogueScenes,
            state.Chronicle.EffectiveCompletedDialogueEntries,
            state.Chronicle.EffectiveDiscoveries,
            newDialogueEntryCount);
        var hardware = new HardwareView(
            state.Hardware.EffectiveOwned,
            state.Hardware.GetPresentationUnlocks(state.Content));

        var activity = ActivityProjection.Create(state.Activities, state.Content);

        return new GameView(
            player,
            new OperationsView(operations),
            unlocks,
            narrative,
            activity,
            hardware,
            BotnetHandlers.CreateView(state.Botnet, state.Balance, modifiers),
            CloudServerHandlers.CreateView(state.Network, state.Balance),
            state.Mode);
    }
}
