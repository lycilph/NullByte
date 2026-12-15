using System.Collections.Immutable;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Progression;

namespace NullByte.Core.GameRuntime.Queries;

/// <summary>Requests the capability-filtered gameplay guide for the current run.</summary>
public sealed record GetJournalGuideQuery : IGameQuery<ImmutableArray<JournalGuideEntry>>;

/// <summary>An immutable guide entry that explains an unlocked gameplay capability.</summary>
/// <param name="UnlockedByMilestoneName">
/// Display name of the first milestone (in catalog order) granting the entry's capability,
/// or <c>null</c> when no milestone grants it (initially available or condition/program granted).
/// </param>
/// <param name="PathOrder">
/// Position of the entry on the progression path: entries are ordered by granting milestone
/// index, then by authored entry order. The highest <c>PathOrder</c> is the newest guide.
/// </param>
public sealed record JournalGuideEntry(
    string Id,
    string Title,
    string Content,
    string? UnlockedByMilestoneName,
    int PathOrder);

internal sealed class GetJournalGuideQueryHandler(CapabilityAvailability availability)
    : IGameQueryHandler<GetJournalGuideQuery, ImmutableArray<JournalGuideEntry>>
{
    private static readonly (string Id, string Title, string Content, string Capability)[] Entries =
    [
        ("journal.status", "STATUS", "Inspect the local runtime and player state with: status\nAvailable commands: status, money, skills", "player.inspect"),
        ("journal.host", "HOST CONTROLS", "Use help to see available commands. save and load manage your saves. exit leaves the game.\nAvailable commands: help, journal, save, load, saves, reset, clear, exit (quit)", "host.controls"),
        ("journal.scan", "NETWORK DISCOVERY", "Use scan to discover hosts connected to your current server.\nAvailable command: scan", "network.scan"),
        ("journal.analyze", "NETWORK ANALYSIS", "Use analyze <host> to inspect a discovered server before connecting.\nAvailable command: analyze <host>", "network.analyze"),
        ("journal.connect", "NETWORK CONNECTION", "Use connect <host> to move between discovered hosts. Use home to return to your home server.\nAvailable commands: connect <host>, home", "network.connect"),
        ("journal.root", "ACCESS", "Use nuke <host> when your hacking level is sufficient to gain root access. Some hosts also need open ports: analyze shows them, and openport opens one once you own its program from the dark web.\nAvailable commands: nuke <host>, openport <port>", "server.root-access"),
        ("journal.operations", "SERVER OPERATIONS", "On a rooted server, hack, grow and weaken change its resources and security.\nAvailable commands: hack, grow, weaken", "server.operations"),
        ("journal.files", "FILES", "Use ls, cd and pwd to navigate. Use cat to read files. edit can create or change files.\nAvailable commands: ls, cd, pwd, cat, rm, mkdir, rmdir, mv, scp, edit (vscode if enabled)", "files.navigation"),
        ("journal.scripts", "AUTOMATION", "Create a script with edit, then run <file> to start it.\nAvailable command: run <file>", "scripts.execute"),
        ("journal.processes", "PROCESS INSPECTION", "Inspect running scripts and their memory use.\nAvailable commands: mem, free, ps", "scripts.inspect"),
        ("journal.process-control", "PROCESS CONTROL", "Stop running scripts when they are no longer needed.\nAvailable commands: kill, killall", "scripts.control"),
        ("journal.expansion", "EXPANSION", "Your operational profile now includes distributed resources and optional human systems. Use help to explore the commands that are currently available.\nAvailable commands: botnet, botnet buy, botnet upgrade, study, train, work, crime, stop, focus, activity", "botnet.inspect"),
        ("journal.cloud", "CLOUD SERVERS", "Cloud servers are extra servers you own, with RAM for your scripts. Use cloud to list them.\nAvailable commands: cloud, cloud buy, cloud upgrade, cloud rename", "cloud.inspect"),
        ("journal.factions", "FACTIONS", "Factions invite you once you meet their conditions. Use factions to see who has, join one, then work for it to earn reputation. Reputation buys augmentations; installing them starts a new run but keeps them.\nAvailable commands: factions, faction, augmentations, install", "factions.inspect"),
        ("journal.system", "SYSTEM CHANNEL", "Use system to open a channel to SYSTEM and put questions to it. Pick an option with system <number>. Close the channel with system close.\nAvailable command: system", "system.dialog")
    ];

    public ImmutableArray<JournalGuideEntry> Handle(GetJournalGuideQuery query, NullByte.Domain.GameState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        // Order every authored entry by its granting milestone (catalog order), then authored
        // order, so PathOrder is a stable path position independent of which entries are unlocked.
        var milestoneByCapability = new Dictionary<string, (int Index, ProgressionMilestone Milestone)>(StringComparer.Ordinal);
        var milestones = availability.Milestones;
        for (var index = 0; index < milestones.Length; index++)
        {
            foreach (var capabilityId in milestones[index].GrantedCapabilityIds)
            {
                milestoneByCapability.TryAdd(capabilityId, (index, milestones[index]));
            }
        }

        var ordered = Entries
            .Select((entry, authoredIndex) => (entry, authoredIndex))
            .OrderBy(item => milestoneByCapability.TryGetValue(item.entry.Capability, out var grant) ? grant.Index : -1)
            .ThenBy(item => item.authoredIndex)
            .ToArray();

        var result = new List<JournalGuideEntry>();
        for (var pathOrder = 0; pathOrder < ordered.Length; pathOrder++)
        {
            var entry = ordered[pathOrder].entry;
            if (!availability.IsAvailable(state, entry.Capability))
            {
                continue;
            }

            string? milestoneName = milestoneByCapability.TryGetValue(entry.Capability, out var grant)
                ? grant.Milestone.Name
                : null;
            result.Add(new JournalGuideEntry(entry.Id, entry.Title, entry.Content, milestoneName, pathOrder));
        }

        return result.ToImmutableArray();
    }
}
