using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Progression;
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
}
