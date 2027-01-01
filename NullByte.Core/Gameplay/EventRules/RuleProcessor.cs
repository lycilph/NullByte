using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.EventRules;

internal static class RuleProcessor
{
    public static void Process(IGameContext context, List<GameEvent> pendingEvents, int startIndex)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(pendingEvents);

        var index = startIndex;
        while (index < pendingEvents.Count)
        {
            var triggeringEvent = pendingEvents[index];
            if (!context.Content.Rules.IsDefaultOrEmpty)
            {
                foreach (var rule in context.Content.Rules)
                {
                    if (!EventRuleMatcher.Matches(rule, triggeringEvent))
                        continue;
                    if (rule.TutorialOnly && context.Mode == GameMode.Freeplay)
                        continue;

                    _ = RuleExecutor.TryApply(context, rule, triggeringEvent);
                }
            }

            QueueEligibleScenes(context);
            index++;
        }

        AnnouncePendingScenes(context);
    }

    private static void QueueEligibleScenes(IGameContext context)
    {
        if (context.Mode != GameMode.Tutorial)
            return;

        foreach (var entry in context.Content.Dialogues)
        {
            if (entry.Kind != DialogueEntryKind.Scene ||
                context.Chronicle.IsDialogueEntryCompleted(entry.Id) ||
                context.Chronicle.IsDialogueScenePending(entry.Id))
            {
                continue;
            }

            if (!NarrativeConditionEvaluator.Evaluate(
                    context.Chronicle,
                    context.Programs,
                    context.Mode,
                    entry.Requirements))
            {
                continue;
            }

            if (!context.Chronicle.QueueDialogueScene(entry.Id, entry.RootNodeId))
                continue;

            var scene = context.Chronicle.FindQueuedDialogueScene(entry.Id);
            if (scene is not null)
            {
                scene.Announced = true;
                context.Emit(new DialogueSceneQueued(entry.Id, entry.PendingNotice));
            }
        }
    }

    private static void AnnouncePendingScenes(IGameContext context)
    {
        if (context.Mode != GameMode.Tutorial)
            return;

        foreach (var scene in context.Chronicle.QueuedDialogueScenes)
        {
            if (scene.Announced)
                continue;

            var entry = context.Content.FindDialogueEntry(scene.EntryId);
            if (entry is null)
                continue;

            scene.Announced = true;
            context.Emit(new DialogueSceneQueued(scene.EntryId, entry.PendingNotice));
        }
    }
}
