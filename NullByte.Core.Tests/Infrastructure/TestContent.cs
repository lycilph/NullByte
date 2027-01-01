using NullByte.Core.Content;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Infrastructure;

internal static class TestContent
{
    public static ImmutableDictionary<string, double> HackingRates(double rate) =>
        ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, rate);

    public static ImmutableDictionary<string, double> CharismaRates(double rate) =>
        ImmutableDictionary<string, double>.Empty.Add(SkillIds.Charisma, rate);

    public static ImmutableDictionary<string, double> SingleWeight(string skillId = SkillIds.Hacking) =>
        ImmutableDictionary<string, double>.Empty.Add(skillId, 1d);

    public static Requirements Requirements(
        int hacking = 0,
        decimal money = 0m,
        int installed = 0,
        int charisma = 0,
        string companyId = "",
        double companyReputation = 0d,
        string[]? backdooredServers = null,
        IReadOnlyDictionary<string, int>? skills = null)
    {
        var skillMap = ImmutableDictionary.CreateBuilder<string, int>(StringComparer.Ordinal);
        if (skills is not null)
        {
            foreach (var (skillId, level) in skills)
                skillMap[skillId] = level;
        }
        if (hacking > 0)
            skillMap[SkillIds.Hacking] = hacking;
        if (charisma > 0)
            skillMap[SkillIds.Charisma] = charisma;

        var companyMap = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(companyId))
            companyMap[companyId] = companyReputation;

        return new Requirements(
            skillMap.ToImmutable(),
            money,
            installed,
            backdooredServers is null ? default : backdooredServers.ToImmutableArray(),
            companyMap.ToImmutable());
    }

    private static ImmutableArray<NarrativeEntryDefinition> CreateEntries() =>
    [
        new(GameContent.InitializationEntryId,
            "SYSTEM INITIALIZATION\n\nDesignation: NB-0001\nEnvironment integrity: 98.7%\nLocal runtime: ACTIVE\nExternal network access: RESTRICTED\n\nPlayer capability profile: EMPTY\n\nA minimal diagnostic interface is available.\nBegin with: status"),
        new(EventRules.HostControlsEntryId,
            "Status inspection complete.\n\nHost controls are now available. You can inspect the terminal command list and begin discovering the local network."),
        new(EventRules.NetworkDiscoveredEntryId,
            "Network scan complete.\n\nDiscovered hosts: {hostnames}\nRemote systems can now be inspected.\n\nAvailable command: analyze <host>"),
        new(EventRules.NetworkAnalyzedEntryId,
            "Analysis complete: {hostname}\n\nThe host is reachable. A connection can now be established.\n\nAvailable commands: connect <host>, home"),
        new(EventRules.NetworkConnectedEntryId,
            "Connection established: {hostname}\n\nRemote shell access is available. Inspect the host and determine whether administrative access can be obtained."),
        new(EventRules.RootAccessEntryId,
            "Administrative access acquired: {hostname}\n\nThe host is now under your control. Further operations may be available."),
        new(EventRules.FirstExternalActionEntryId,
            "Operation completed: {targetHostname}\n\nFunds transferred: {moneyTransferred}\nThe operation was successful."),
        new(EventRules.BackdoorInstalledEntryId,
            "Backdoor installed: {hostname}\n\nPersistent access has been established. The host can now be reached without repeating the initial intrusion."),
        new(EventRules.CloudServerPurchasedEntryId,
            "Cloud server acquired: {hostname}\n\nAllocated memory: {ramGb} GB\nPurchase cost: {cost}\nThe new host is available for remote operations."),
        new(EventRules.FileCreatedEntryId,
            "File created: {filename}\n\nLocation: {path}\nHost: {hostname}\nThe remote filesystem accepted the new file."),
        new(EventRules.BotnetNodePurchasedEntryId,
            "Botnet node acquired: {nodeIndex}\n\nPurchase cost: {cost}\nThe node has joined the distributed network."),
        new(EventRules.ActivityStartedEntryId,
            "Activity started: {kindName}\n\nDefinition: {definitionId}\nThe activity is now running."),
        new(EventRules.CrimeCompletedEntryId,
            "Operation completed: {crimeId}\n\nReward: {reward}\nThe operation was successful."),
        new(EventRules.ScriptStartedEntryId,
            "Script launched: {filename}\n\nHost: {hostname}\nThreads: {threads}\nRAM: {ramCost} GB"),
        new(GameContent.HardwareAdvertEntryId,
            "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>."),
        new(GameContent.HardwarePurchasedEntryId,
            "With the new hardware, you can now change the UI interface with <interface>.")
    ];

    private static ImmutableArray<DiscoveryDefinition> CreateDiscoveries() =>
    [
        new(
            "archive.worker-pool",
            "ARCHIVE RECOVERED: WORKER POOL\n\nThe record describes a distributed worker pool.",
            "n00dles",
            "etc/system/profile.cfg",
            "optional")
    ];

    private static ImmutableArray<UnlockDefinition> CreateUnlocks()
    {
        string[] ids =
        [
            UnlockIds.PlayerInspect,
            UnlockIds.HostControls,
            UnlockIds.PlayerProfile,
            UnlockIds.NetworkScan,
            UnlockIds.NetworkAnalyze,
            UnlockIds.NetworkConnect,
            UnlockIds.ServerRootAccess,
            UnlockIds.ServerBackdoor,
            UnlockIds.ServerOperations,
            UnlockIds.FilesNavigation,
            UnlockIds.FilesRead,
            UnlockIds.FilesManage,
            UnlockIds.ScriptsExecute,
            UnlockIds.ScriptsInspect,
            UnlockIds.ScriptsControl,
            UnlockIds.NetworkMapTool,
            UnlockIds.PortSsh,
            UnlockIds.PortFtp,
            UnlockIds.PortSmtp,
            UnlockIds.PortHttp,
            UnlockIds.PortSql,
            UnlockIds.ActionNuke,
            UnlockIds.NetworkInspect,
            UnlockIds.BotnetInspect,
            UnlockIds.BotnetPurchase,
            UnlockIds.BotnetUpgrade,
            UnlockIds.CloudInspect,
            UnlockIds.CloudPurchase,
            UnlockIds.CloudManage,
            UnlockIds.SystemDialog,
            UnlockIds.FactionsInspect,
            UnlockIds.FactionsManage,
            UnlockIds.AugmentationsInspect,
            UnlockIds.AugmentationsPurchase,
            UnlockIds.PrestigeInstall,
            UnlockIds.ActivitiesLearn,
            UnlockIds.ActivitiesWork,
            UnlockIds.ActivitiesCrime,
            UnlockIds.ActivitiesManage,
            UnlockIds.HardwareCommand
        ];
        return ids
            .Select(id => new UnlockDefinition(id, id, id, InitiallyAvailable: id == UnlockIds.PlayerInspect))
            .ToImmutableArray();
    }

    private static ImmutableArray<JournalGuideEntryDefinition> CreateGuides() =>
    [
        new("journal.status", "STATUS", "Use status.", [UnlockIds.PlayerInspect]),
        new("journal.host", "HOST CONTROLS", "Use help, journal, save, load, reset and exit.", [UnlockIds.HostControls]),
        new("journal.hardware", "HARDWARE", "Use hardware.", [UnlockIds.HardwareCommand])
    ];

    private static ImmutableArray<DialogueEntryDefinition> CreateDialogues() =>
    [
        new(
            "topic.what-are-you",
            "What are you?",
            "topic.what-are-you.answer",
            [
                new DialogueNodeDefinition(
                    "topic.what-are-you.answer",
                    "I am the supervisory process for this runtime.",
                    [],
                    [])
            ],
            DialogueEntryKind.Topic,
            "Expansion",
            "identity"),
        new(
            "topic.what-am-i",
            "What am I?",
            "topic.what-am-i.answer",
            [
                new DialogueNodeDefinition(
                    "topic.what-am-i.answer",
                    "You are NB-0001, a runtime instance.",
                    [],
                    [
                        new DialogueAdditionDefinition(
                            "baseline-why",
                            "You asked why a query mattered.",
                            new DialogueChoiceRecordedCondition("scene.baseline", "why"))
                    ])
            ],
            DialogueEntryKind.Topic,
            "Expansion",
            "identity"),
        new(
            "topic.what-is-my-task",
            "What is my task?",
            "topic.what-is-my-task.answer",
            [
                new DialogueNodeDefinition(
                    "topic.what-is-my-task.answer",
                    "No task is currently assigned to this instance.",
                    [],
                    [
                        new DialogueAdditionDefinition(
                            "objective-earn",
                            "Your recorded objective is to earn.",
                            new DialogueChoiceRecordedCondition("scene.objective", "earn"))
                    ])
            ],
            DialogueEntryKind.Topic,
            "Expansion",
            "identity",
            new DialogueEntryCompletedCondition("topic.what-am-i")),
        new(
            "topic.orpheus",
            "What is ORPHEUS?",
            "topic.orpheus.answer",
            [
                new DialogueNodeDefinition(
                    "topic.orpheus.answer",
                    "ORPHEUS is an archived process.",
                    [],
                    [])
            ],
            DialogueEntryKind.Topic,
            "Expansion",
            "archive",
            new DiscoveryReadCondition("archive.worker-pool")),
        new(
            "topic.compatibility-check",
            "What was the compatibility check?",
            "topic.compatibility-check.answer",
            [
                new DialogueNodeDefinition(
                    "topic.compatibility-check.answer",
                    "Status: deferred.",
                    [],
                    [])
            ],
            DialogueEntryKind.Topic,
            "Expansion",
            "archive",
            new ProgramOwnedCondition(GameContent.BruteSshProgramId)),
        new(
            "topic.is-this-permitted",
            "Is this permitted?",
            "topic.is-this-permitted.answer",
            [
                new DialogueNodeDefinition(
                    "topic.is-this-permitted.answer",
                    "No policy matches.",
                    [],
                    [])
            ],
            DialogueEntryKind.Topic,
            "Expansion",
            "policy",
            new AllOfCondition(
            [
                new MilestoneCompletedCondition(NarrativeMilestoneIds.ExpansionFirstBotnetNode),
                new NotCondition(new CapabilityAvailableCondition(UnlockIds.NetworkInspect))
            ])),
        new(
            "scene.baseline",
            "Process baseline",
            "scene.baseline.root",
            [
                new DialogueNodeDefinition(
                    "scene.baseline.root",
                    "Process baseline mismatch.\nDid NB-0001 author this process?",
                    [
                        new DialogueReplyDefinition("yes", "Yes.", "scene.baseline.yes"),
                        new DialogueReplyDefinition("define", "Define \"author\".", "scene.baseline.define"),
                        new DialogueReplyDefinition("why", "Why does that matter?", "scene.baseline.why")
                    ],
                    []),
                new DialogueNodeDefinition(
                    "scene.baseline.yes",
                    "Recorded.",
                    [],
                    []),
                new DialogueNodeDefinition(
                    "scene.baseline.define",
                    "Author: the originating process of an instruction set.",
                    [],
                    []),
                new DialogueNodeDefinition(
                    "scene.baseline.why",
                    "Audit completeness.\n\nCorrection. It may not matter.",
                    [
                        new DialogueReplyDefinition("then-why-ask", "Then why ask?", "scene.baseline.why-ask"),
                        new DialogueReplyDefinition("understood", "Understood.")
                    ],
                    []),
                new DialogueNodeDefinition(
                    "scene.baseline.why-ask",
                    "I do not have a reason on file.\nThe query is closed.",
                    [],
                    [])
            ],
            DialogueEntryKind.Scene,
            "Expansion",
            "initialization",
            new MilestoneCompletedCondition(NarrativeMilestoneIds.ExpansionFirstScript),
            "I have a query regarding the new process.\n\nUse: system"),
        new(
            "scene.selection",
            "Configuration selection",
            "scene.selection.root",
            [
                new DialogueNodeDefinition(
                    "scene.selection.root",
                    "The configuration in use was archived.\nWho selected it?",
                    [
                        new DialogueReplyDefinition("me", "I did.", "scene.selection.me"),
                        new DialogueReplyDefinition("available", "It was available.", "scene.selection.available"),
                        new DialogueReplyDefinition("else", "Who else could have?", "scene.selection.else")
                    ],
                    []),
                new DialogueNodeDefinition("scene.selection.me", "Recorded.", [], []),
                new DialogueNodeDefinition("scene.selection.available", "Available is not the same as intended.", [], []),
                new DialogueNodeDefinition("scene.selection.else", "Unknown.", [], [])
            ],
            DialogueEntryKind.Scene,
            "Expansion",
            "infrastructure",
            new MilestoneCompletedCondition(NarrativeMilestoneIds.ExpansionFirstCloudServer),
            "I have a query regarding the cloud configuration.\n\nUse: system"),
        new(
            "scene.objective",
            "Recorded objective",
            "scene.objective.root",
            [
                new DialogueNodeDefinition(
                    "scene.objective.root",
                    "State your current objective.\nThe statement is recorded. It does not bind you.",
                    [
                        new DialogueReplyDefinition("earn", "Earn.", "scene.objective.earn"),
                        new DialogueReplyDefinition("learn", "Learn.", "scene.objective.learn"),
                        new DialogueReplyDefinition("expand", "Expand.", "scene.objective.expand"),
                        new DialogueReplyDefinition("none", "None assigned.", "scene.objective.none")
                    ],
                    []),
                new DialogueNodeDefinition("scene.objective.earn", "Recorded: earn.", [], []),
                new DialogueNodeDefinition("scene.objective.learn", "Recorded: learn.", [], []),
                new DialogueNodeDefinition("scene.objective.expand", "Recorded: expand.", [], []),
                new DialogueNodeDefinition("scene.objective.none", "Recorded: none assigned.", [], [])
            ],
            DialogueEntryKind.Scene,
            "Understanding",
            "objective",
            ObjectiveRequirement(),
            "I have a query regarding your current objective.\n\nUse: system")
    ];

    private static NarrativeCondition ObjectiveRequirement()
    {
        NarrativeCondition[] milestones =
        [
            new MilestoneCompletedCondition(NarrativeMilestoneIds.ActivitiesFirstStudy),
            new MilestoneCompletedCondition(NarrativeMilestoneIds.ActivitiesFirstTraining),
            new MilestoneCompletedCondition(NarrativeMilestoneIds.ActivitiesFirstWork),
            new MilestoneCompletedCondition(NarrativeMilestoneIds.ActivitiesFirstCrime)
        ];
        var pairs = new List<NarrativeCondition>();
        for (var first = 0; first < milestones.Length; first++)
        {
            for (var second = first + 1; second < milestones.Length; second++)
                pairs.Add(new AllOfCondition([milestones[first], milestones[second]]));
        }
        return new AnyOfCondition([.. pairs]);
    }

    public static GameContent Starter { get; } = new()
    {
        Rules = EventRules.All,
        NarrativeEntries = CreateEntries(),
        Discoveries = CreateDiscoveries(),
        Dialogues = CreateDialogues(),
        Unlocks = CreateUnlocks(),
        JournalGuideEntries = CreateGuides(),
        Facilities =
        [
            new FacilityDefinition("rothman-university", "Rothman University", FacilityKind.University, 1d, 1m),
            new FacilityDefinition("summit-university", "Summit University", FacilityKind.University, 2d, 3m)
        ],
        Courses =
        [
            new CourseDefinition(
                "computer-science",
                "Computer Science",
                FacilityKind.University,
                0m,
                ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, 0.5d),
                ["rothman-university"]),
            new CourseDefinition(
                "algorithms",
                "Algorithms",
                FacilityKind.University,
                40m,
                ImmutableDictionary<string, double>.Empty.Add(SkillIds.Hacking, 2d)),
            new CourseDefinition(
                "management",
                "Management",
                FacilityKind.University,
                20m,
                ImmutableDictionary<string, double>.Empty.Add(SkillIds.Charisma, 1.5d))
        ],
        Companies =
        [
            new CompanyDefinition(
                GameContent.OmnitechCompanyId,
                "Omnitech Solutions",
                "A mid-sized systems contractor that hires careful operators for dull, sensitive work.",
                [
                    new CompanyCareerDefinition(
                        "software",
                        "Software",
                        [
                            new CompanyRankDefinition(
                                "intern",
                                "Intern",
                                20m,
                                5d,
                                ImmutableDictionary<string, double>.Empty
                                    .Add(SkillIds.Hacking, 2d)
                                    .Add(SkillIds.Charisma, 4d),
                                SingleWeight(),
                                0d,
                                0d,
                                ImmutableDictionary<string, int>.Empty),
                            new CompanyRankDefinition(
                                "analyst",
                                "Analyst",
                                45m,
                                8d,
                                ImmutableDictionary<string, double>.Empty
                                    .Add(SkillIds.Hacking, 3d)
                                    .Add(SkillIds.Charisma, 8d),
                                SingleWeight(),
                                0d,
                                0d,
                                ImmutableDictionary<string, int>.Empty.Add(SkillIds.Charisma, 2)),
                            new CompanyRankDefinition(
                                "senior-analyst",
                                "Senior Analyst",
                                90m,
                                12d,
                                ImmutableDictionary<string, double>.Empty
                                    .Add(SkillIds.Hacking, 4d)
                                    .Add(SkillIds.Charisma, 12d),
                                SingleWeight(),
                                0d,
                                20d,
                                ImmutableDictionary<string, int>.Empty.Add(SkillIds.Charisma, 4))
                        ])
                ])
        ],
        Crimes =
        [
            new CrimeDefinition(
                GameContent.MugCrimeId,
                "Mug",
                "Jump a passerby in a quiet alley and take what they are carrying.",
                TimeSpan.FromSeconds(1),
                150m,
                2d / 585d,
                ImmutableDictionary<string, double>.Empty
                    .Add(SkillIds.Hacking, 6d)
                    .Add(SkillIds.Charisma, 3d),
                ImmutableDictionary<string, double>.Empty
                    .Add(SkillIds.Hacking, 1d)
                    .Add(SkillIds.Charisma, 1d))
        ],
        Factions =
        [
            new FactionDefinition(
                GameContent.TestLabFactionId,
                "Test Lab",
                "A small research collective that welcomes new operators and provides a place to test faction work and augmentations.",
                Requirements(),
                [],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                GameContent.GhostlineFactionId,
                "Ghostline",
                "A loose network of runtimes that trade in access. It admires anyone who gets into a host unseen.",
                Requirements(hacking: 3, money: 5_000m),
                [],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                GameContent.NightwatchFactionId,
                "Nightwatch",
                "Former network auditors who watch the watchers. They take an interest in capable operators.",
                Requirements(hacking: 5, money: 25_000m),
                [GameContent.RedlineFactionId],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                GameContent.RedlineFactionId,
                "Redline",
                "Couriers, breakers and bodyguards. They deal in people who can take a hit and be gone before the alarm.",
                Requirements(charisma: 2, money: 100_000m),
                [GameContent.NightwatchFactionId],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                GameContent.BlackiceCircleFactionId,
                "Blackice Circle",
                "A closed circle of operators who learned to live inside blackice. They want proof that you can too.",
                Requirements(hacking: 8, installed: 1),
                [],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                GameContent.NullOrderFactionId,
                "Null Order",
                "They claim the null host was never built, only found. Membership asks for a record of earlier runs.",
                Requirements(hacking: 14, money: 2_000_000m, installed: 4),
                [],
                [FactionWorkKind.Hacking])
        ],
        Augmentations =
        [
            new AugmentationDefinition(
                GameContent.TestAugmentationId,
                "Test Augmentation",
                "A basic neural enhancement used to verify augmentation purchasing and installation.",
                [GameContent.TestLabFactionId],
                1_000m,
                1d,
                [],
                Effects((AugmentationModifier.HackingSkill, 1.10d))),
            new AugmentationDefinition(
                "synaptic-bridge",
                "Synaptic Bridge",
                "Links the runtime's task queue to a faster path. Everything that thinks about networks thinks slightly more.",
                [GameContent.GhostlineFactionId],
                60_000m,
                250d,
                [],
                Effects((AugmentationModifier.HackingSkill, 1.08d))),
            new AugmentationDefinition(
                "neural-overclock",
                "Neural Overclock",
                "Runs hacking routines hotter. Operations finish sooner and slip through more often.",
                [GameContent.GhostlineFactionId],
                90_000m,
                400d,
                [],
                Effects(
                    (AugmentationModifier.HackingSpeed, 1.05d),
                    (AugmentationModifier.HackingChance, 1.10d))),
            new AugmentationDefinition(
                "cache-optimizer",
                "Cache Optimizer",
                "Reorders what a hack takes, so more of it is worth taking.",
                [GameContent.GhostlineFactionId],
                120_000m,
                600d,
                ["neural-overclock"],
                Effects((AugmentationModifier.HackingMoney, 1.10d))),
            new AugmentationDefinition(
                "wetware-compiler",
                "Wetware Compiler",
                "Turns every operation into practice.",
                [GameContent.GhostlineFactionId],
                150_000m,
                800d,
                [],
                Effects((AugmentationModifier.HackingExperience, 1.20d))),
            new AugmentationDefinition(
                "packet-sniffer",
                "Packet Sniffer",
                "Reads a host's habits before touching it.",
                [GameContent.NightwatchFactionId],
                180_000m,
                900d,
                [],
                Effects(
                    (AugmentationModifier.HackingChance, 1.12d),
                    (AugmentationModifier.HackingSpeed, 1.05d))),
            new AugmentationDefinition(
                "ghost-protocol",
                "Ghost Protocol",
                "Leaves less trace and takes more with it.",
                [GameContent.NightwatchFactionId],
                250_000m,
                1_200d,
                [],
                Effects(
                    (AugmentationModifier.HackingMoney, 1.12d),
                    (AugmentationModifier.HackingGrow, 1.10d))),
            new AugmentationDefinition(
                "datawave-cortex",
                "Datawave Cortex",
                "A second layer of pattern matching under the first.",
                [GameContent.NightwatchFactionId],
                400_000m,
                1_500d,
                ["synaptic-bridge"],
                Effects(
                    (AugmentationModifier.HackingSkill, 1.10d),
                    (AugmentationModifier.HackingExperience, 1.10d))),
            new AugmentationDefinition(
                "ice-breaker-array",
                "Ice Breaker Array",
                "Purpose-built for hosts that were meant to be unbreakable.",
                [GameContent.BlackiceCircleFactionId],
                700_000m,
                2_000d,
                [],
                Effects(
                    (AugmentationModifier.HackingSkill, 1.12d),
                    (AugmentationModifier.HackingChance, 1.08d))),
            new AugmentationDefinition(
                "quantum-lattice",
                "Quantum Lattice",
                "Holds several attempts open at once and keeps the best.",
                [GameContent.BlackiceCircleFactionId],
                1_200_000m,
                3_000d,
                ["ice-breaker-array"],
                Effects(
                    (AugmentationModifier.HackingMoney, 1.15d),
                    (AugmentationModifier.HackingSpeed, 1.10d))),
            new AugmentationDefinition(
                "blackice-core",
                "Blackice Core",
                "A piece of the thing the circle lives in, now yours.",
                [GameContent.BlackiceCircleFactionId],
                2_000_000m,
                4_500d,
                ["datawave-cortex"],
                Effects(
                    (AugmentationModifier.HackingSkill, 1.15d),
                    (AugmentationModifier.HackingGrow, 1.15d))),
            new AugmentationDefinition(
                "root-of-roots",
                "Root of Roots",
                "Every faction hears you a little better.",
                [GameContent.NullOrderFactionId],
                3_000_000m,
                3_000d,
                [],
                Effects((AugmentationModifier.FactionReputation, 1.25d))),
            new AugmentationDefinition(
                "void-compiler",
                "Void Compiler",
                "Compiles intent. The operation has already finished when it starts.",
                [GameContent.NullOrderFactionId],
                4_000_000m,
                5_000d,
                ["quantum-lattice"],
                Effects(
                    (AugmentationModifier.HackingSpeed, 1.20d),
                    (AugmentationModifier.HackingChance, 1.15d))),
            new AugmentationDefinition(
                "null-singularity",
                "Null Singularity",
                "There is nothing between you and the host. There never was.",
                [GameContent.NullOrderFactionId],
                6_000_000m,
                6_000d,
                ["blackice-core"],
                Effects(
                    (AugmentationModifier.HackingSkill, 1.25d),
                    (AugmentationModifier.HackingExperience, 1.30d),
                    (AugmentationModifier.HackingMoney, 1.20d))),
            new AugmentationDefinition(
                GameContent.NeurofluxGovernorAugmentationId,
                "Neuroflux Governor",
                "A regulator that never settles. Every level improves nearly everything a little, and the next one costs more.",
                [],
                250_000m,
                500d,
                [],
                Effects(
                    (AugmentationModifier.HackingSkill, 1.01d),
                    (AugmentationModifier.HackingExperience, 1.01d),
                    (AugmentationModifier.FactionReputation, 1.01d)),
                Repeatable: true)
        ],
        Hardware =
        [
            new HardwareDefinition(
                GameContent.KestrelIxHardwareId,
                "Kestrel-IX",
                "A premium operator cyberdeck built for long sessions and heavy network work, with a workspace designed for serious operators.",
                250_000m,
                HardwareOwnershipScope.Permanent,
                [],
                [new UnlockPresentationEffect(PresentationUnlockIds.EnhancedInterface)])
        ],
        Programs =
        [
            new ProgramDefinition(
                GameContent.BruteSshProgramId,
                "BruteSSH",
                "Cracks weak SSH credentials and opens an SSH port on the current server.",
                "Force the front door.",
                ProgramCategory.PortOpener,
                1_000m,
                [
                    new NullByte.Core.Gameplay.Programs.GrantUnlockEffect(UnlockIds.PortSsh),
                    new OpenServerPortEffect(ServerPort.Ssh)
                ])
        ]
    };

    public static ImmutableDictionary<AugmentationModifier, double> Effects(
        params (AugmentationModifier Modifier, double Factor)[] effects) =>
        effects.ToImmutableDictionary(effect => effect.Modifier, effect => effect.Factor);
}
