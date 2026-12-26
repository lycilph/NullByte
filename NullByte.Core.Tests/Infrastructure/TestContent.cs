using NullByte.Core.Content;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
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

    public static GameContent Starter { get; } = new()
    {
        NarrativeEntries =
        [
            new NarrativeEntryDefinition(
                GameContent.FirstHackEntryId,
                "First successful breach on {TargetHostname}. Something is listening back."),
            new NarrativeEntryDefinition(
                GameContent.FirstScanEntryId,
                "You have opened the door to a wider world, you can now <connect> to other servers."),
            new NarrativeEntryDefinition(
                GameContent.HardwareAdvertEntryId,
                "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>."),
            new NarrativeEntryDefinition(
                GameContent.HardwarePurchasedEntryId,
                "With the new hardware, you can now change the UI interface with <interface>.")
        ],
        Discoveries =
        [
            new DiscoveryDefinition(
                GameContent.BootstrapDiscoveryId,
                "Bootstrap log recovered from {Hostname}:{Path}. An earlier initialization left a message before yours.")
        ],
        Dialogues =
        [
            new DialogueEntryDefinition(
                GameContent.BootstrapDialogueId,
                "Earlier initialization",
                "start",
                [
                    new DialogueNodeDefinition(
                        "start",
                        "A recovered bootstrap fragment asks: who initialized you?",
                        [
                            new DialogueReplyDefinition(
                                "query",
                                "Search the fragment for a signature.",
                                "query-result"),
                            new DialogueReplyDefinition(
                                "ignore",
                                "Set the fragment aside for now.",
                                "ignore-result")
                        ]),
                    new DialogueNodeDefinition(
                        "query-result",
                        "No signature is present. Only the same checksum written before your own boot.",
                        []),
                    new DialogueNodeDefinition(
                        "ignore-result",
                        "The fragment waits quietly in your records.",
                        [])
                ])
        ],
        Unlocks =
        [
            new UnlockDefinition(
                UnlockIds.RemoteConnect,
                "Remote connection",
                "Connect to discovered servers."),
            new UnlockDefinition(
                UnlockIds.HardwareCommand,
                "Hardware catalogue",
                "Browse and purchase hardware upgrades from the terminal."),
            new UnlockDefinition(
                UnlockIds.DialogueCommand,
                "Dialogue channel",
                "Review queued dialogue scenes and choose replies.")
        ],
        JournalGuideEntries =
        [
            new JournalGuideEntryDefinition(
                "guide.remote-connect",
                "NETWORK CONNECTION",
                "Use connect <host> to move between discovered hosts. Use home to return to your home server.",
                [UnlockIds.RemoteConnect]),
            new JournalGuideEntryDefinition(
                "guide.hardware",
                "HARDWARE",
                "Use hardware to inspect the catalogue and hardware buy <hardware> to purchase upgrades.",
                [UnlockIds.HardwareCommand]),
            new JournalGuideEntryDefinition(
                "guide.dialogue",
                "DIALOGUE",
                "Use dialogue to review queued scenes, dialogue <entry> <reply> to choose a reply, and dialogue <entry> complete to finish a scene.",
                [UnlockIds.DialogueCommand])
        ],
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
                1_000m,
                [new OpenServerPortEffect(ServerPort.Ssh)])
        ]
    };

    private static ImmutableDictionary<AugmentationModifier, double> Effects(
        params (AugmentationModifier Modifier, double Factor)[] effects) =>
        effects.ToImmutableDictionary(effect => effect.Modifier, effect => effect.Factor);
}
