using NullByte.Core.Contracts;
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

        if (state.Progression.IsCompleted(rule.Scope, rule.Id))
            return CommandResult<bool>.Success(false);
        if (rule.CanApply is not null && !rule.CanApply(state))
            return CommandResult<bool>.Success(false);

        var pendingEntries = new List<(string DefinitionId, string Text)>();
        foreach (var effect in rule.Effects)
        {
            switch (effect)
            {
                case LogEntryEffect logEntry:
                    var definition = state.Content.FindNarrativeEntry(logEntry.EntryId);
                    if (definition is null)
                    {
                        return CommandResult<bool>.Rejected(
                            "narrative-entry-not-found",
                            $"Narrative entry '{logEntry.EntryId}' does not exist.");
                    }

                    pendingEntries.Add((definition.Id, RenderTemplate(definition.TextTemplate, command.TriggeringEvent)));
                    break;
                default:
                    throw new InvalidOperationException($"Unsupported rule effect '{effect.GetType().Name}'.");
            }
        }

        state.Progression.Complete(rule.Scope, rule.Id);
        Emit(new RuleApplied(rule.Id, rule.Scope));
        foreach (var (definitionId, text) in pendingEntries)
        {
            var entry = state.Progression.AddEntry(rule.Scope, definitionId, text);
            Emit(new NarrativeEntryAdded(entry.Id, entry.DefinitionId, entry.Text, entry.Scope));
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
