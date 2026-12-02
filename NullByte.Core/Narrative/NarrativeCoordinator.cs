using System.Globalization;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Narrative.Dialogue;
using NullByte.Core.Services;

namespace NullByte.Core.Narrative;

/// <summary>
/// Converts successful gameplay events into one-time tutorial milestones.
/// All methods and subscribed events are expected to run on the game thread.
/// </summary>
public sealed class NarrativeCoordinator : IDisposable
{
    private readonly GameState state;
    private readonly NetworkService network;
    private readonly ServerActions actions;
    private readonly CloudServerService cloudServers;
    private readonly NarrativeContentCatalog content;
    private readonly BotnetService? botnet;
    private readonly ActivityService? activities;
    private readonly DialogueService? dialogue;

    /// <param name="state">The game state that owns the narrative state.</param>
    /// <param name="network">Reports scans, analyses and connections.</param>
    /// <param name="actions">Reports root access and hacks.</param>
    /// <param name="cloudServers">Reports cloud-server purchases.</param>
    /// <param name="content">The authored content, or null for the default catalog.</param>
    /// <param name="botnet">Reports botnet purchases. Without it the botnet milestone is never reached.</param>
    /// <param name="activities">Reports started activities and crime attempts. Without it their milestones are never reached.</param>
    /// <param name="dialogue">Tells which SYSTEM scenes are waiting. Without it no scene is ever announced.</param>
    public NarrativeCoordinator(
        GameState state,
        NetworkService network,
        ServerActions actions,
        CloudServerService cloudServers,
        NarrativeContentCatalog? content = null,
        BotnetService? botnet = null,
        ActivityService? activities = null,
        DialogueService? dialogue = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(network);
        ArgumentNullException.ThrowIfNull(actions);

        this.state = state;
        this.network = network;
        this.actions = actions;
        this.cloudServers = cloudServers;
        this.content = content ?? NarrativeContentFactory.CreateDefault();
        this.botnet = botnet;
        this.activities = activities;
        this.dialogue = dialogue;
        network.ServersDiscovered += OnServersDiscovered;
        network.ServerAnalyzed += OnServerAnalyzed;
        network.ServerConnected += OnServerConnected;
        actions.RootAccessGained += OnRootAccessGained;
        actions.BackdoorInstalled += OnBackdoorInstalled;
        actions.HackCompleted += OnHackCompleted;
        cloudServers.ServerPurchased += OnCloudServerPurchased;
        state.FileSystem.Changed += OnFileSystemChanged;

        if (botnet is not null)
            botnet.NodePurchased += OnBotnetNodePurchased;

        if (activities is not null)
        {
            activities.ActivityStarted += OnActivityStarted;
            activities.CrimeAttempted += OnCrimeAttempted;
        }
    }

    public event Action<NarrativeMessage>? MessagePublished;

    /// <summary>Records a registered discovery after the player successfully reads its file.</summary>
    public bool FileRead(string hostname, string path)
    {
        if (!content.TryGetDiscovery(hostname, path, out var discovery) || discovery is null)
            return false;

        if (!state.Narrative.DiscoverDiscovery(discovery.Id))
            return false;

        if (state.Narrative.IsFreeplay || string.IsNullOrWhiteSpace(discovery.Message))
            return true;

        if (!state.Narrative.DeliverMessage(discovery.Id))
            return true;

        Publish(new NarrativeMessage(discovery.Id, discovery.Message));
        AnnounceScenes();
        return true;
    }

    public void Dispose()
    {
        network.ServersDiscovered -= OnServersDiscovered;
        network.ServerAnalyzed -= OnServerAnalyzed;
        network.ServerConnected -= OnServerConnected;
        actions.RootAccessGained -= OnRootAccessGained;
        actions.BackdoorInstalled -= OnBackdoorInstalled;
        actions.HackCompleted -= OnHackCompleted;
        cloudServers.ServerPurchased -= OnCloudServerPurchased;
        state.FileSystem.Changed -= OnFileSystemChanged;

        if (botnet is not null)
            botnet.NodePurchased -= OnBotnetNodePurchased;

        if (activities is not null)
        {
            activities.ActivityStarted -= OnActivityStarted;
            activities.CrimeAttempted -= OnCrimeAttempted;
        }
    }

    public void Initialize()
    {
        if (state.Narrative.IsFreeplay)
            return;

        if (!state.Narrative.CompletedMilestones.Contains("tutorial.initialization.complete"))
            Complete("system.initialization", null, "player.inspect");

        // A game that is loaded may have scenes that became available in an earlier session, or before this version.
        AnnounceScenes();
    }

    /// <summary>
    /// Returns concise tutorial guidance for capabilities the player has already unlocked.
    /// This is deliberately derived from capability state rather than from terminal history,
    /// so the essential instructions remain available after save/load.
    /// </summary>
    public IReadOnlyList<NarrativeMessage> GetTutorialGuide()
    {
        var messages = new List<NarrativeMessage>();

        AddIfAvailable(messages, "journal.status", "STATUS\nInspect the local runtime and player state with: status\nAvailable commands: status, money, skills", "player.inspect");
        AddIfAvailable(messages, "journal.host", "HOST CONTROLS\nUse help to see available commands. save and load manage your saves. exit leaves the game.\nAvailable commands: help, journal, save, load, saves, reset, clear, exit (quit)", "host.controls");
        AddIfAvailable(messages, "journal.scan", "NETWORK DISCOVERY\nUse scan to discover hosts connected to your current server.\nAvailable command: scan", "network.scan");
        AddIfAvailable(messages, "journal.analyze", "NETWORK ANALYSIS\nUse analyze <host> to inspect a discovered server before connecting.\nAvailable command: analyze <host>", "network.analyze");
        AddIfAvailable(messages, "journal.connect", "NETWORK CONNECTION\nUse connect <host> to move between discovered hosts. Use home to return to your home server.\nAvailable commands: connect <host>, home", "network.connect");
        AddIfAvailable(messages, "journal.root", "ACCESS\nUse nuke <host> when your hacking level is sufficient to gain root access. Some hosts also need open ports: analyze shows them, and openport opens one once you own its program from the dark web.\nAvailable commands: nuke <host>, openport <port>", "server.root-access");
        AddIfAvailable(messages, "journal.operations", "SERVER OPERATIONS\nOn a rooted server, hack, grow and weaken change its resources and security.\nAvailable commands: hack, grow, weaken", "server.operations");
        AddIfAvailable(messages, "journal.files", "FILES\nUse ls, cd and pwd to navigate. Use cat to read files. edit can create or change files.\nAvailable commands: ls, cd, pwd, cat, rm, mkdir, rmdir, mv, scp, edit (vscode if enabled)", "files.navigation");
        AddIfAvailable(messages, "journal.scripts", "AUTOMATION\nCreate a script with edit, then run <file> to start it. Use ps to inspect processes and kill to stop them.\nAvailable commands: run <file>, mem, free, ps, kill, killall", "scripts.execute");
        AddIfAvailable(messages, "journal.expansion", "EXPANSION\nYour operational profile now includes distributed resources and optional human systems. Use help to explore the commands that are currently available.\nAvailable commands: botnet, botnet buy, botnet upgrade, study, train, work, crime, stop, focus, activity", "botnet.inspect");
        AddIfAvailable(messages, "journal.cloud", "CLOUD SERVERS\nCloud servers are extra servers you own, with RAM for your scripts. Use cloud to list them.\nAvailable commands: cloud, cloud buy, cloud upgrade, cloud rename", "cloud.inspect");
        AddIfAvailable(messages, "journal.factions", "FACTIONS\nFactions invite you once you meet their conditions. Use factions to see who has, join one, then work for it to earn reputation. Reputation buys augmentations; installing them starts a new run but keeps them.\nAvailable commands: factions, faction, augmentations, install", "factions.inspect");
        AddIfAvailable(messages, "journal.system", "SYSTEM CHANNEL\nUse system to open a channel to SYSTEM and put questions to it. Pick an option with system <number>. Close the channel with system close.\nAvailable command: system", "system.dialog");

        return messages;
    }

    private void AddIfAvailable(List<NarrativeMessage> messages, string id, string text, string capability)
    {
        if (state.Narrative.HasCapability(capability))
            messages.Add(new NarrativeMessage(id, text));
    }

    public void StatusUsed()
    {
        Complete("system.host-controls", null, "host.controls", "network.scan", "player.profile");
    }

    private void OnServersDiscovered(IReadOnlyList<string> hostnames)
    {
        if (hostnames.Count == 0)
            return;

        Complete("system.network-discovered", new Dictionary<string, string>
        {
            ["hostnames"] = string.Join(", ", hostnames)
        }, "network.analyze");
    }

    private void OnServerAnalyzed(string hostname)
    {
        Complete("system.network-analyzed", new Dictionary<string, string> { ["hostname"] = hostname },
            "network.connect", "network.inspect");
    }

    private void OnServerConnected(string hostname)
    {
        Complete("system.network-connected", new Dictionary<string, string> { ["hostname"] = hostname },
            "server.root-access");
    }

    private void OnRootAccessGained(string hostname)
    {
        Complete("system.root-access", new Dictionary<string, string> { ["hostname"] = hostname },
            "server.operations", "server.backdoor");
    }

    private void OnBackdoorInstalled(string hostname)
    {
        Complete("system.first-backdoor", new Dictionary<string, string> { ["hostname"] = hostname },
            FactionCapabilities);
    }

    /// <summary>What the first backdoor unlocks. Saves that already have one are given the same by the save migration.</summary>
    internal static readonly string[] FactionCapabilities =
    [
        "factions.inspect", "factions.manage", "augmentations.inspect", "augmentations.purchase", "prestige.install"
    ];

    public void ScriptStarted()
    {
        Complete("system.first-script", null,
            "scripts.inspect", "scripts.control", "botnet.inspect", "botnet.purchase", "botnet.upgrade",
            "activities.learn", "activities.work", "activities.crime", "activities.manage", "system.dialog");
    }

    private void OnBotnetNodePurchased(int nodeIndex)
    {
        Complete("system.first-botnet-node", new Dictionary<string, string>
        {
            ["node"] = (nodeIndex + 1).ToString(CultureInfo.InvariantCulture)
        }, "cloud.inspect", "cloud.purchase", "cloud.manage");
    }

    private void OnActivityStarted(Activity activity)
    {
        switch (activity)
        {
            case ClassActivity { Course.Kind: FacilityKind.University } course:
                Complete("system.first-study", new Dictionary<string, string> { ["course"] = course.Course.Name });
                break;

            case ClassActivity { Course.Kind: FacilityKind.Gym } course:
                Complete("system.first-training", new Dictionary<string, string> { ["course"] = course.Course.Name });
                break;

            case JobActivity job:
                Complete("system.first-work", new Dictionary<string, string>
                {
                    ["company"] = job.Company.Name,
                    ["career"] = job.Career.Name
                });
                break;
        }
    }

    // A failed attempt does not count, like every other first-success milestone.
    private void OnCrimeAttempted(CrimeAttempt attempt)
    {
        if (!attempt.Succeeded)
            return;

        Complete("system.first-crime", new Dictionary<string, string> { ["crime"] = attempt.Activity.Crime.Name });
    }

    private void OnCloudServerPurchased(string hostname)
    {
        Complete("system.cloud-expansion", new Dictionary<string, string> { ["hostname"] = hostname });
    }

    private void OnHackCompleted(string hostname, bool succeeded)
    {
        if (!succeeded)
            return;

        Complete("system.first-external-action", new Dictionary<string, string> { ["hostname"] = hostname },
            "files.navigation", "files.read", "files.manage");
    }

    private void OnFileSystemChanged(FileChange change)
    {
        if (change.Kind != FileChangeKind.Created || change.IsDirectory)
            return;

        Complete("system.first-file-created", new Dictionary<string, string>
        {
            ["hostname"] = change.Hostname,
            ["filename"] = change.Filename
        }, "scripts.execute");
    }

    private void Publish(NarrativeMessage message)
    {
        var handlers = MessagePublished;
        if (handlers is null)
            return;

        foreach (Action<NarrativeMessage> handler in handlers.GetInvocationList())
        {
            try
            {
                handler(message);
            }
            catch (Exception exception)
            {
                System.Diagnostics.Trace.TraceError(
                    $"A narrative message observer failed for '{message.Id}': {exception}");
            }
        }
    }

    private void Complete(string entryId, IReadOnlyDictionary<string, string>? values, params string[] capabilities)
    {
        if (state.Narrative.IsFreeplay)
            return;

        var entry = content.GetRequired(entryId);
        if (state.Narrative.CompletedMilestones.Contains(entry.MilestoneId))
            return;

        foreach (var capability in capabilities)
            state.Narrative.UnlockCapability(capability);

        state.Narrative.CompleteMilestone(entry.MilestoneId);

        if (state.Narrative.DeliverMessage(entry.Id))
            Publish(new NarrativeMessage(entry.Id, entry.Render(values)));

        AnnounceScenes();
    }

    // Tells the player, once per scene, that SYSTEM has a query waiting. The notice follows the milestone message that made the scene available.
    private void AnnounceScenes()
    {
        if (dialogue is null || state.Narrative.IsFreeplay)
            return;

        foreach (var scene in dialogue.GetPendingScenes())
        {
            var id = DialogueService.PendingMessageId(scene.Id);

            if (state.Narrative.DeliverMessage(id))
                Publish(new NarrativeMessage(id, scene.PendingNotice!));
        }
    }
}
