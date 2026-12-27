using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Skills;
using System.Globalization;

namespace NullByte.Presentation.Terminal;

public static class TerminalFormat
{
    public static TerminalEntry Error(string message) => new(message, TerminalEntryKind.Error);

    public static string Path(string path) => path.Length == 0 ? "/" : "/" + path;

    public static string Location(string hostname, string directory) => $"{hostname}:{Path(directory)}";

    public static TerminalEntry? Notification(GameEvent gameEvent) => gameEvent switch
    {
        SkillLevelGained skill => new TerminalEntry(
            $"{SkillIds.GetDisplayName(skill.Skill)} level increased to {skill.NewLevel}.",
            TerminalEntryKind.System),
        NarrativeEntryAdded narrative => new TerminalEntry(
            $"Narrative: {narrative.Text}",
            TerminalEntryKind.System),
        DiscoveryRecorded discovery => new TerminalEntry(
            $"Discovery recorded: {discovery.DiscoveryId}.",
            TerminalEntryKind.System),
        DialogueSceneQueued dialogue => new TerminalEntry(
            dialogue.PendingNotice ?? $"Dialogue scene queued: {dialogue.EntryId}.",
            TerminalEntryKind.System),
        DialogueEntryCompleted completed => new TerminalEntry(
            $"Dialogue entry completed: {completed.EntryId}.",
            TerminalEntryKind.System),
        ActivityStopped { Reason: ActivityStopReason.InsufficientFunds } => new TerminalEntry(
            "Activity stopped: insufficient funds.",
            TerminalEntryKind.System),
        FactionInvited invited => new TerminalEntry(
            $"Faction invitation received: {invited.FactionId}.",
            TerminalEntryKind.System),
        CompanyPromoted promoted => new TerminalEntry(
            $"Promoted to {promoted.NewRankId} at {promoted.CompanyId}.",
            TerminalEntryKind.System),
        _ => null
    };

    public static TerminalEntry HackCompletion(HackCompleted hack) => hack.Succeeded
        ? new TerminalEntry(
            $"Hack complete on {hack.TargetHostname}: stole ${hack.MoneyStolen.ToString("N2", CultureInfo.InvariantCulture)}, " +
            $"security {hack.SecurityAfter.ToString("0.00", CultureInfo.InvariantCulture)}, " +
            $"+{hack.ExperienceGained.ToString("0.0", CultureInfo.InvariantCulture)} XP.",
            TerminalEntryKind.Output)
        : new TerminalEntry(
            $"Hack failed on {hack.TargetHostname}: " +
            $"security {hack.SecurityAfter.ToString("0.00", CultureInfo.InvariantCulture)}, " +
            $"+{hack.ExperienceGained.ToString("0.0", CultureInfo.InvariantCulture)} XP.",
            TerminalEntryKind.System);

    public static TerminalEntry GrowCompletion(GrowCompleted grow) =>
        new(
            $"Grow complete on {grow.TargetHostname}: added ${grow.MoneyGrown.ToString("N2", CultureInfo.InvariantCulture)}, " +
            $"security {grow.SecurityAfter.ToString("0.00", CultureInfo.InvariantCulture)}, " +
            $"+{grow.ExperienceGained.ToString("0.0", CultureInfo.InvariantCulture)} XP.",
            TerminalEntryKind.Output);

    public static TerminalEntry WeakenCompletion(WeakenCompleted weaken) =>
        new(
            $"Weaken complete on {weaken.TargetHostname}: removed {weaken.SecurityReduced.ToString("0.00", CultureInfo.InvariantCulture)} security " +
            $"to {weaken.SecurityAfter.ToString("0.00", CultureInfo.InvariantCulture)}, " +
            $"+{weaken.ExperienceGained.ToString("0.0", CultureInfo.InvariantCulture)} XP.",
            TerminalEntryKind.Output);

    public static TerminalEntry BackdoorCompletion(BackdoorCompleted backdoor) =>
        new(
            $"Backdoor installed on {backdoor.TargetHostname}. You can now connect to it directly from anywhere.",
            TerminalEntryKind.Output);

    public static TerminalEntry OperationCanceled(OperationCanceled canceled)
    {
        var type = canceled.Type.Length == 0
            ? canceled.Type
            : $"{char.ToUpperInvariant(canceled.Type[0])}{canceled.Type[1..]}";
        return new(
            $"{type} on {canceled.TargetHostname} canceled.",
            TerminalEntryKind.System);
    }

    public static IReadOnlyList<TerminalEntry> OperationOutcome<TStarted>(
        OperationWaitOutcome<TStarted> outcome,
        string fallbackMessage,
        Func<GameEvent, IReadOnlyList<TerminalEntry>> formatCompletion)
        where TStarted : IOperationStart =>
        outcome switch
        {
            OperationWaitOutcome<TStarted>.Rejected rejected =>
                [Error(rejected.Message ?? fallbackMessage)],
            OperationWaitOutcome<TStarted>.Completed completed =>
                formatCompletion(completed.Event),
            OperationWaitOutcome<TStarted>.Canceled canceled =>
                [OperationCanceled(canceled.Event)],
            _ => []
        };
}
