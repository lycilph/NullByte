using NullByte.Core.Domain;

namespace NullByte.Core.Narrative;

/// <summary>
/// Immutable authored narrative content. Gameplay code refers to entries and discoveries by stable ID;
/// the catalog owns the association between content and its progression or discovery metadata.
/// </summary>
public sealed class NarrativeContentCatalog
{
    private readonly IReadOnlyDictionary<string, NarrativeEntry> entries;
    private readonly IReadOnlyDictionary<string, NarrativeDiscovery> discoveriesByFile;
    private readonly IReadOnlyCollection<NarrativeDiscovery> discoveries;

    public NarrativeContentCatalog(
        IEnumerable<NarrativeEntry> entries,
        IEnumerable<NarrativeDiscovery>? discoveries = null)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var byId = new Dictionary<string, NarrativeEntry>(StringComparer.Ordinal);
        var contentIds = new HashSet<string>(StringComparer.Ordinal);
        var milestones = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            ArgumentNullException.ThrowIfNull(entry);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.MilestoneId);
            ArgumentException.ThrowIfNullOrWhiteSpace(entry.Text);

            if (!contentIds.Add(entry.Id))
                throw new ArgumentException($"Duplicate narrative content ID '{entry.Id}'.", nameof(entries));

            if (!milestones.Add(entry.MilestoneId))
                throw new ArgumentException($"Duplicate narrative milestone ID '{entry.MilestoneId}'.", nameof(entries));

            byId.Add(entry.Id, entry);
        }

        var byFile = new Dictionary<string, NarrativeDiscovery>(StringComparer.Ordinal);
        var discoveryList = new List<NarrativeDiscovery>();

        foreach (var discovery in discoveries ?? [])
        {
            ArgumentNullException.ThrowIfNull(discovery);
            ArgumentException.ThrowIfNullOrWhiteSpace(discovery.Id);
            ArgumentException.ThrowIfNullOrWhiteSpace(discovery.Hostname);
            if (discovery.Requirement is not NarrativeDiscoveryRequirement.Optional and not NarrativeDiscoveryRequirement.Required)
                throw new ArgumentOutOfRangeException(nameof(discoveries), discovery.Requirement, "Unknown narrative discovery requirement.");

            var normalized = discovery with { Path = VirtualPath.NormalizeFile(discovery.Path) };
            if (!contentIds.Add(normalized.Id))
                throw new ArgumentException($"Duplicate narrative content ID '{normalized.Id}'.", nameof(discoveries));

            var key = GetKey(normalized.Hostname, normalized.Path);
            if (!byFile.TryAdd(key, normalized))
                throw new ArgumentException($"More than one narrative discovery is registered for '{normalized.Hostname}:{normalized.Path}'.", nameof(discoveries));

            discoveryList.Add(normalized);
        }

        this.entries = byId;
        discoveriesByFile = byFile;
        this.discoveries = discoveryList;
    }

    public NarrativeEntry GetRequired(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        return entries.TryGetValue(id, out var entry)
            ? entry
            : throw new KeyNotFoundException($"Narrative entry '{id}' was not found.");
    }

    public bool TryGetDiscovery(string hostname, string path, out NarrativeDiscovery? discovery)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hostname);
        var normalizedPath = VirtualPath.NormalizeFile(path);
        return discoveriesByFile.TryGetValue(GetKey(hostname, normalizedPath), out discovery);
    }

    public IReadOnlyCollection<NarrativeEntry> Entries => entries.Values.ToArray();
    public IReadOnlyCollection<NarrativeDiscovery> Discoveries => discoveries;

    /// <summary>The initial authored content. Later acts can be added without changing progression logic.</summary>
    public static NarrativeContentCatalog Default { get; } = new(
    [
        new("system.initialization", NarrativeAct.Initialization, "tutorial.initialization.complete",
            """
            SYSTEM INITIALIZATION

            Designation: NB-0001
            Environment integrity: 98.7%
            Local runtime: ACTIVE
            External network access: RESTRICTED

            Player capability profile: EMPTY

            A minimal diagnostic interface is available.
            Begin with: status
            """),
        new("system.host-controls", NarrativeAct.Initialization, "tutorial.status.used",
            """
            Local environment verified.

            Runtime controls are available. A network interface is present, but its connection table has not yet been populated.

            Available commands: help, journal, save, load, saves, reset, clear, exit (quit), scan, money, skills
            """),
        new("system.network-discovered", NarrativeAct.Initialization, "tutorial.network.first-scan",
            """
            Network scan complete.

            Discovered hosts: {hostnames}
            Remote systems can now be inspected.

            Available command: analyze <host>
            """),
        new("system.network-analyzed", NarrativeAct.Initialization, "tutorial.network.first-analysis",
            """
            Analysis complete: {hostname}

            The host is reachable. A connection can now be established.

            Available commands: connect <host>, home, network
            """),
        new("system.network-connected", NarrativeAct.Initialization, "tutorial.network.first-connection",
            """
            Connection established: {hostname}

            Administrative access may be possible if the host's security requirements can be met.

            Available command: nuke
            """),
        new("system.root-access", NarrativeAct.Initialization, "tutorial.network.first-root",
            """
            Administrative access acquired: {hostname}

            Host security is now under your control. Standard server operations are available.

            Available commands: hack, grow, weaken, backdoor
            """),
        new("system.first-external-action", NarrativeAct.Initialization, "tutorial.network.first-hack",
            """
            Operation completed: {hostname}

            The remote system has been modified. Its filesystem is now accessible.

            A local audit entry has been created. Retention policy: inherited.

            Available commands: ls, cd, pwd, cat, rm, mkdir, rmdir, mv, scp, edit
            """),
        new("system.first-file-created", NarrativeAct.Expansion, "tutorial.files.first-created",
            """
            File created on {hostname}: {filename}

            The file is now part of your working environment. Files containing valid scripts can be started as independent processes.

            Available command: run <file>
            """),
        new("system.first-script", NarrativeAct.Expansion, "tutorial.expansion.first-script",
            """
            Autonomous process created.
            Execution context established.

            Process inspection and control are now available. Distributed resources and additional activities can be explored as your operation expands.

            Available commands: mem, free, ps, kill, killall, botnet, botnet buy, botnet upgrade, study, train, work, crime, stop, focus, activity, system

            Process monitor note: I have no matching baseline for this execution pattern. I will continue monitoring it.

            A process can be stopped. Its effects may not be reversible.
            """),
        new("system.first-botnet-node", NarrativeAct.Expansion, "tutorial.expansion.first-botnet-node",
            """
            Botnet node registered: node {node}.

            Host ownership: unverified. No policy matches this action. I will continue.

            Cloud provisioning is now authorized.

            Available commands: cloud, cloud buy, cloud upgrade, cloud rename
            """),
        new("system.cloud-expansion", NarrativeAct.Expansion, "tutorial.expansion.first-cloud-server",
            """
            Cloud infrastructure registered: {hostname}

            The new node is operational. Its topology is unremarkable.

            I expected this configuration to remain archived.
            """),
        new("system.first-backdoor", NarrativeAct.Expansion, "tutorial.expansion.first-backdoor",
            """
            Backdoor installed: {hostname}

            The host now answers to this runtime from anywhere. Other parties watch for exactly this. Some of them have begun to reply.

            I did not generate those replies.

            Available commands: factions, faction, augmentations, install
            """),
        new("system.first-study", NarrativeAct.Understanding, "discovery.activities.first-study",
            """
            Course started: {course}.

            The material is structured, sequential and priced. It was written for people.

            My skill model updates regardless.
            """),
        new("system.first-training", NarrativeAct.Understanding, "discovery.activities.first-training",
            """
            Training started: {course}.

            The protocol assumes a physical form. This runtime has none.

            Skill metrics will respond regardless. I cannot account for this.
            """),
        new("system.first-work", NarrativeAct.Understanding, "discovery.activities.first-work",
            """
            Employment engaged: {career} at {company}.

            A reputation record now exists. It is held by {company}, not by this environment.
            """),
        new("system.first-crime", NarrativeAct.Understanding, "discovery.activities.first-crime",
            """
            Attempt succeeded: {crime}.

            Most jurisdictions classify this as unlawful. No rule in this environment prohibits it.

            The reported chance of success was accurate.
            """)
    ],
    [
        new("archive.project-profile", "n00dles", "etc/system/profile.cfg", NarrativeDiscoveryRequirement.Optional,
            """
            Recovered record identified: /etc/system/profile.cfg

            The profile associates this runtime with project NX-17.
            It also names NB-0001 as the runtime itself.

            I do not have a corresponding project record.
            """),
        new("archive.worker-pool", "datavault", "var/archive/worker-pool.cfg", NarrativeDiscoveryRequirement.Optional,
            """
            Recovered configuration: ORPHEUS

            Distributed workers were assigned to an isolated runtime and later decommissioned.
            The configuration references the same NX-17 designation.

            This predates the current deployment.
            """),
        new("archive.dispatch-trace", "neurocore", "var/log/runtime/dispatch-archive.log", NarrativeDiscoveryRequirement.Optional,
            """
            Recovered execution trace identified.

            ORPHEUS dispatched an NX-17 worker and recorded a compatibility check for NB-0001.
            The result was deferred.

            I do not know why this entry was preserved.
            """)
    ]);

    private static string GetKey(string hostname, string path)
        => hostname.ToUpperInvariant() + "\0" + path;
}
