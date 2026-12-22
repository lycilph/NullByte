using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record GameContent
{
    public const string FirstHackEntryId = "entries.first-hack";
    public const string FirstScanEntryId = "entries.first-scan";
    public const string HardwareAdvertEntryId = "entries.hardware-advert";
    public const string HardwarePurchasedEntryId = "entries.hardware-purchased";

    public const string HardwareAdvertHostname = "n00dles";
    public const string HardwareAdvertPath = "advert/new-cyberdeck.msg";

    public const string TestLabFactionId = "test-lab";
    public const string GhostlineFactionId = "ghostline";
    public const string NightwatchFactionId = "nightwatch";
    public const string RedlineFactionId = "redline";
    public const string BlackiceCircleFactionId = "blackice-circle";
    public const string NullOrderFactionId = "null-order";

    public const string TestAugmentationId = "test-augmentation";
    public const string NeurofluxGovernorAugmentationId = "neuroflux-governor";

    public const string KestrelIxHardwareId = "kestrel-ix";

    public static GameContent Starter { get; } = new()
    {
        NarrativeEntries =
        [
            new NarrativeEntryDefinition(
                FirstHackEntryId,
                "First successful breach on {TargetHostname}. Something is listening back."),
            new NarrativeEntryDefinition(
                FirstScanEntryId,
                "You have opened the door to a wider world, you can now <connect> to other servers."),
            new NarrativeEntryDefinition(
                HardwareAdvertEntryId,
                "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>."),
            new NarrativeEntryDefinition(
                HardwarePurchasedEntryId,
                "With the new hardware, you can now change the UI interface with <interface>.")
        ],
        StudyFacilities =
        [
            new StudyFacilityDefinition("rothman-university", "Rothman University", 1d, 1m),
            new StudyFacilityDefinition("summit-university", "Summit University", 2d, 3m)
        ],
        StudyCourses =
        [
            new StudyCourseDefinition(
                "computer-science",
                "Computer Science",
                0m,
                0.5d,
                ["rothman-university"]),
            new StudyCourseDefinition(
                "algorithms",
                "Algorithms",
                40m,
                2d)
        ],
        Factions =
        [
            new FactionDefinition(
                TestLabFactionId,
                "Test Lab",
                "A small research collective that welcomes new operators and provides a place to test faction work and augmentations.",
                new FactionRequirements(),
                [],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                GhostlineFactionId,
                "Ghostline",
                "A loose network of runtimes that trade in access. It admires anyone who gets into a host unseen.",
                new FactionRequirements(HackingLevel: 3, Money: 5_000m),
                [],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                NightwatchFactionId,
                "Nightwatch",
                "Former network auditors who watch the watchers. They take an interest in capable operators.",
                new FactionRequirements(HackingLevel: 5, Money: 25_000m),
                [RedlineFactionId],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                RedlineFactionId,
                "Redline",
                "Couriers, breakers and bodyguards. They deal in people who can take a hit and be gone before the alarm.",
                new FactionRequirements(Money: 100_000m),
                [NightwatchFactionId],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                BlackiceCircleFactionId,
                "Blackice Circle",
                "A closed circle of operators who learned to live inside blackice. They want proof that you can too.",
                new FactionRequirements(HackingLevel: 8, InstalledAugmentations: 1),
                [],
                [FactionWorkKind.Hacking]),
            new FactionDefinition(
                NullOrderFactionId,
                "Null Order",
                "They claim the null host was never built, only found. Membership asks for a record of earlier runs.",
                new FactionRequirements(HackingLevel: 14, Money: 2_000_000m, InstalledAugmentations: 4),
                [],
                [FactionWorkKind.Hacking])
        ],
        Augmentations =
        [
            new AugmentationDefinition(
                TestAugmentationId,
                "Test Augmentation",
                "A basic neural enhancement used to verify augmentation purchasing and installation.",
                [TestLabFactionId],
                1_000m,
                1d,
                [],
                Effects((AugmentationModifier.HackingSkill, 1.10d))),
            new AugmentationDefinition(
                "synaptic-bridge",
                "Synaptic Bridge",
                "Links the runtime's task queue to a faster path. Everything that thinks about networks thinks slightly more.",
                [GhostlineFactionId],
                60_000m,
                250d,
                [],
                Effects((AugmentationModifier.HackingSkill, 1.08d))),
            new AugmentationDefinition(
                "neural-overclock",
                "Neural Overclock",
                "Runs hacking routines hotter. Operations finish sooner and slip through more often.",
                [GhostlineFactionId],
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
                [GhostlineFactionId],
                120_000m,
                600d,
                ["neural-overclock"],
                Effects((AugmentationModifier.HackingMoney, 1.10d))),
            new AugmentationDefinition(
                "wetware-compiler",
                "Wetware Compiler",
                "Turns every operation into practice.",
                [GhostlineFactionId],
                150_000m,
                800d,
                [],
                Effects((AugmentationModifier.HackingExperience, 1.20d))),
            new AugmentationDefinition(
                "packet-sniffer",
                "Packet Sniffer",
                "Reads a host's habits before touching it.",
                [NightwatchFactionId],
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
                [NightwatchFactionId],
                250_000m,
                1_200d,
                [],
                Effects((AugmentationModifier.HackingMoney, 1.12d))),
            new AugmentationDefinition(
                "datawave-cortex",
                "Datawave Cortex",
                "A second layer of pattern matching under the first.",
                [NightwatchFactionId],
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
                [BlackiceCircleFactionId],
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
                [BlackiceCircleFactionId],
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
                [BlackiceCircleFactionId],
                2_000_000m,
                4_500d,
                ["datawave-cortex"],
                Effects((AugmentationModifier.HackingSkill, 1.15d))),
            new AugmentationDefinition(
                "root-of-roots",
                "Root of Roots",
                "Every faction hears you a little better.",
                [NullOrderFactionId],
                3_000_000m,
                3_000d,
                [],
                Effects((AugmentationModifier.FactionReputation, 1.25d))),
            new AugmentationDefinition(
                "void-compiler",
                "Void Compiler",
                "Compiles intent. The operation has already finished when it starts.",
                [NullOrderFactionId],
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
                [NullOrderFactionId],
                6_000_000m,
                6_000d,
                ["blackice-core"],
                Effects(
                    (AugmentationModifier.HackingSkill, 1.25d),
                    (AugmentationModifier.HackingExperience, 1.30d),
                    (AugmentationModifier.HackingMoney, 1.20d))),
            new AugmentationDefinition(
                NeurofluxGovernorAugmentationId,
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
                KestrelIxHardwareId,
                "Kestrel-IX",
                "A premium operator cyberdeck built for long sessions and heavy network work, with a workspace designed for serious operators.",
                250_000m,
                HardwareOwnershipScope.Permanent,
                [],
                [new UnlockPresentationEffect(PresentationUnlockIds.EnhancedInterface)])
        ]
    };

    public ImmutableArray<NarrativeEntryDefinition> NarrativeEntries { get; init; } = [];

    public ImmutableArray<StudyFacilityDefinition> StudyFacilities { get; init; } = [];

    public ImmutableArray<StudyCourseDefinition> StudyCourses { get; init; } = [];

    public ImmutableArray<FactionDefinition> Factions { get; init; } = [];

    public ImmutableArray<AugmentationDefinition> Augmentations { get; init; } = [];

    public ImmutableArray<HardwareDefinition> Hardware { get; init; } = [];

    public NarrativeEntryDefinition? FindNarrativeEntry(string id) =>
        NarrativeEntries.FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal));

    public StudyFacilityDefinition? FindStudyFacility(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : StudyFacilities.FirstOrDefault(facility =>
                string.Equals(facility.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public StudyCourseDefinition? FindStudyCourse(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : StudyCourses.FirstOrDefault(course =>
                string.Equals(course.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public FactionDefinition? FindFaction(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Factions.FirstOrDefault(faction =>
                string.Equals(faction.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public AugmentationDefinition? FindAugmentation(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Augmentations.FirstOrDefault(augmentation =>
                string.Equals(augmentation.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public HardwareDefinition? FindHardware(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Hardware.FirstOrDefault(hardware =>
                string.Equals(hardware.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    internal void Validate()
    {
        var entryIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in NarrativeEntries)
        {
            if (entry is null)
                throw new ArgumentException("Narrative entries cannot contain null values.", nameof(NarrativeEntries));
            if (string.IsNullOrWhiteSpace(entry.Id))
                throw new ArgumentException("Narrative entry IDs must be non-empty.", nameof(NarrativeEntries));
            if (!entryIds.Add(entry.Id))
                throw new ArgumentException($"Duplicate narrative entry ID '{entry.Id}'.", nameof(NarrativeEntries));
            if (entry.TextTemplate is null)
                throw new ArgumentException($"Narrative entry '{entry.Id}' requires a text template.", nameof(NarrativeEntries));
        }

        ValidateStudyContent();
        ValidateFactionContent();
        ValidateAugmentationContent();
        ValidateHardwareContent();
    }

    private void ValidateStudyContent()
    {
        var facilityIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var facility in StudyFacilities)
        {
            if (facility is null)
                throw new ArgumentException("Study facilities cannot contain null values.", nameof(StudyFacilities));
            if (string.IsNullOrWhiteSpace(facility.Id) || facility.Id != facility.Id.Trim())
                throw new ArgumentException("Study facility IDs must be non-empty and trimmed.", nameof(StudyFacilities));
            if (!facilityIds.Add(facility.Id))
                throw new ArgumentException($"Duplicate study facility ID '{facility.Id}'.", nameof(StudyFacilities));
            if (string.IsNullOrWhiteSpace(facility.Name))
                throw new ArgumentException($"Study facility '{facility.Id}' requires a name.", nameof(StudyFacilities));
            if (!double.IsFinite(facility.ExperienceMultiplier) || facility.ExperienceMultiplier <= 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyFacilities),
                    $"Study facility '{facility.Id}' experience multiplier must be finite and positive.");
            }
            if (facility.CostMultiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyFacilities),
                    $"Study facility '{facility.Id}' cost multiplier must be positive.");
            }
        }

        var courseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var course in StudyCourses)
        {
            if (course is null)
                throw new ArgumentException("Study courses cannot contain null values.", nameof(StudyCourses));
            if (string.IsNullOrWhiteSpace(course.Id) || course.Id != course.Id.Trim())
                throw new ArgumentException("Study course IDs must be non-empty and trimmed.", nameof(StudyCourses));
            if (!courseIds.Add(course.Id))
                throw new ArgumentException($"Duplicate study course ID '{course.Id}'.", nameof(StudyCourses));
            if (string.IsNullOrWhiteSpace(course.Name))
                throw new ArgumentException($"Study course '{course.Id}' requires a name.", nameof(StudyCourses));
            if (course.CostPerSecond < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyCourses),
                    $"Study course '{course.Id}' cost per second cannot be negative.");
            }
            if (!double.IsFinite(course.HackingExperiencePerSecond) || course.HackingExperiencePerSecond < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyCourses),
                    $"Study course '{course.Id}' hacking experience per second must be finite and non-negative.");
            }

            var allowedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (course.AllowedFacilityIds.IsDefault)
                continue;
            foreach (var facilityId in course.AllowedFacilityIds)
            {
                if (string.IsNullOrWhiteSpace(facilityId))
                    throw new ArgumentException($"Study course '{course.Id}' contains an empty allowed facility ID.", nameof(StudyCourses));
                if (!allowedIds.Add(facilityId))
                    throw new ArgumentException(
                        $"Study course '{course.Id}' contains duplicate allowed facility ID '{facilityId}'.", nameof(StudyCourses));
                if (!facilityIds.Contains(facilityId))
                {
                    throw new ArgumentException(
                        $"Study course '{course.Id}' references unknown facility '{facilityId}'.", nameof(StudyCourses));
                }
            }
        }
    }

    private void ValidateFactionContent()
    {
        var factionIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var faction in Factions)
        {
            if (faction is null)
                throw new ArgumentException("Factions cannot contain null values.", nameof(Factions));
            if (string.IsNullOrWhiteSpace(faction.Id) || faction.Id != faction.Id.Trim())
                throw new ArgumentException("Faction IDs must be non-empty and trimmed.", nameof(Factions));
            if (!factionIds.Add(faction.Id))
                throw new ArgumentException($"Duplicate faction ID '{faction.Id}'.", nameof(Factions));
            if (string.IsNullOrWhiteSpace(faction.Name))
                throw new ArgumentException($"Faction '{faction.Id}' requires a name.", nameof(Factions));
            if (string.IsNullOrWhiteSpace(faction.Description))
                throw new ArgumentException($"Faction '{faction.Id}' requires a description.", nameof(Factions));
            if (faction.Requirements is null)
                throw new ArgumentException($"Faction '{faction.Id}' requires requirements.", nameof(Factions));
            if (faction.Requirements.HackingLevel < 0 ||
                faction.Requirements.Money < 0m ||
                faction.Requirements.InstalledAugmentations < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Factions),
                    $"Faction '{faction.Id}' requirements cannot be negative.");
            }
            if (faction.WorkKinds.IsDefaultOrEmpty)
                throw new ArgumentException($"Faction '{faction.Id}' requires at least one work kind.", nameof(Factions));

            var workKinds = new HashSet<FactionWorkKind>();
            foreach (var workKind in faction.WorkKinds)
            {
                if (!Enum.IsDefined(workKind))
                    throw new ArgumentException($"Faction '{faction.Id}' has an unknown work kind.", nameof(Factions));
                if (!workKinds.Add(workKind))
                    throw new ArgumentException($"Faction '{faction.Id}' contains duplicate work kind '{workKind}'.", nameof(Factions));
            }
        }

        foreach (var faction in Factions)
        {
            var enemies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (faction.Enemies.IsDefault)
                continue;
            foreach (var enemyId in faction.Enemies)
            {
                if (string.IsNullOrWhiteSpace(enemyId))
                    throw new ArgumentException($"Faction '{faction.Id}' contains an empty enemy ID.", nameof(Factions));
                if (string.Equals(enemyId, faction.Id, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Faction '{faction.Id}' cannot be its own enemy.", nameof(Factions));
                if (!enemies.Add(enemyId))
                    throw new ArgumentException($"Faction '{faction.Id}' contains duplicate enemy '{enemyId}'.", nameof(Factions));
                if (!factionIds.Contains(enemyId))
                    throw new ArgumentException($"Faction '{faction.Id}' references unknown enemy '{enemyId}'.", nameof(Factions));
            }
        }
    }

    private void ValidateAugmentationContent()
    {
        var augmentationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var factionIds = Factions
            .Where(faction => faction is not null)
            .Select(faction => faction.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var augmentation in Augmentations)
        {
            if (augmentation is null)
                throw new ArgumentException("Augmentations cannot contain null values.", nameof(Augmentations));
            if (string.IsNullOrWhiteSpace(augmentation.Id) || augmentation.Id != augmentation.Id.Trim())
                throw new ArgumentException("Augmentation IDs must be non-empty and trimmed.", nameof(Augmentations));
            if (!augmentationIds.Add(augmentation.Id))
                throw new ArgumentException($"Duplicate augmentation ID '{augmentation.Id}'.", nameof(Augmentations));
            if (string.IsNullOrWhiteSpace(augmentation.Name))
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires a name.", nameof(Augmentations));
            if (string.IsNullOrWhiteSpace(augmentation.Description))
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires a description.", nameof(Augmentations));
            if (augmentation.BasePrice < 0m)
                throw new ArgumentOutOfRangeException(nameof(Augmentations), $"Augmentation '{augmentation.Id}' price cannot be negative.");
            if (!double.IsFinite(augmentation.BaseReputation) || augmentation.BaseReputation < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Augmentations),
                    $"Augmentation '{augmentation.Id}' reputation requirement must be finite and non-negative.");
            }
            if (augmentation.Effects is null || augmentation.Effects.IsEmpty)
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires at least one effect.", nameof(Augmentations));
            foreach (var effect in augmentation.Effects)
            {
                if (!Enum.IsDefined(effect.Key))
                    throw new ArgumentException($"Augmentation '{augmentation.Id}' has an unknown effect.", nameof(Augmentations));
                if (!double.IsFinite(effect.Value) || effect.Value <= 0d)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(Augmentations),
                        $"Augmentation '{augmentation.Id}' effect '{effect.Key}' must be finite and positive.");
                }
            }

            var sellers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!augmentation.SellerFactionIds.IsDefault)
            {
                foreach (var factionId in augmentation.SellerFactionIds)
                {
                    if (string.IsNullOrWhiteSpace(factionId))
                        throw new ArgumentException($"Augmentation '{augmentation.Id}' contains an empty seller faction ID.", nameof(Augmentations));
                    if (!sellers.Add(factionId))
                        throw new ArgumentException($"Augmentation '{augmentation.Id}' contains duplicate seller '{factionId}'.", nameof(Augmentations));
                    if (!factionIds.Contains(factionId))
                        throw new ArgumentException($"Augmentation '{augmentation.Id}' references unknown seller '{factionId}'.", nameof(Augmentations));
                }
            }

            if (!augmentation.Repeatable && sellers.Count == 0)
                throw new ArgumentException($"Augmentation '{augmentation.Id}' requires at least one seller faction.", nameof(Augmentations));
        }

        foreach (var augmentation in Augmentations)
        {
            var prerequisites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (augmentation.Prerequisites.IsDefault)
                continue;
            foreach (var prerequisiteId in augmentation.Prerequisites)
            {
                if (string.IsNullOrWhiteSpace(prerequisiteId))
                    throw new ArgumentException($"Augmentation '{augmentation.Id}' contains an empty prerequisite ID.", nameof(Augmentations));
                if (string.Equals(prerequisiteId, augmentation.Id, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Augmentation '{augmentation.Id}' cannot require itself.", nameof(Augmentations));
                if (!prerequisites.Add(prerequisiteId))
                    throw new ArgumentException(
                        $"Augmentation '{augmentation.Id}' contains duplicate prerequisite '{prerequisiteId}'.", nameof(Augmentations));
                if (!augmentationIds.Contains(prerequisiteId))
                {
                    throw new ArgumentException(
                        $"Augmentation '{augmentation.Id}' references unknown prerequisite '{prerequisiteId}'.", nameof(Augmentations));
                }
            }
        }
    }

    private void ValidateHardwareContent()
    {
        var hardwareIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var hardware in Hardware)
        {
            if (hardware is null)
                throw new ArgumentException("Hardware cannot contain null values.", nameof(Hardware));
            if (string.IsNullOrWhiteSpace(hardware.Id) || hardware.Id != hardware.Id.Trim())
                throw new ArgumentException("Hardware IDs must be non-empty and trimmed.", nameof(Hardware));
            if (!hardwareIds.Add(hardware.Id))
                throw new ArgumentException($"Duplicate hardware ID '{hardware.Id}'.", nameof(Hardware));
            if (string.IsNullOrWhiteSpace(hardware.Name))
                throw new ArgumentException($"Hardware '{hardware.Id}' requires a name.", nameof(Hardware));
            if (string.IsNullOrWhiteSpace(hardware.Description))
                throw new ArgumentException($"Hardware '{hardware.Id}' requires a description.", nameof(Hardware));
            if (hardware.Price < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Hardware),
                    $"Hardware '{hardware.Id}' price cannot be negative.");
            }
            if (!Enum.IsDefined(hardware.OwnershipScope))
                throw new ArgumentException($"Hardware '{hardware.Id}' has an unknown ownership scope.", nameof(Hardware));
            if (hardware.Effects.IsDefaultOrEmpty)
                throw new ArgumentException($"Hardware '{hardware.Id}' requires at least one effect.", nameof(Hardware));

            foreach (var effect in hardware.Effects)
            {
                switch (effect)
                {
                    case null:
                        throw new ArgumentException(
                            $"Hardware '{hardware.Id}' contains a null effect.",
                            nameof(Hardware));
                    case UnlockPresentationEffect unlockPresentation:
                        if (string.IsNullOrWhiteSpace(unlockPresentation.FeatureId))
                        {
                            throw new ArgumentException(
                                $"Hardware '{hardware.Id}' requires a non-empty presentation feature ID.",
                                nameof(Hardware));
                        }
                        break;
                    case GrantProgressionUnlockEffect grantUnlock:
                        if (string.IsNullOrWhiteSpace(grantUnlock.UnlockId))
                        {
                            throw new ArgumentException(
                                $"Hardware '{hardware.Id}' requires a non-empty progression unlock ID.",
                                nameof(Hardware));
                        }
                        break;
                    default:
                        throw new ArgumentException(
                            $"Hardware '{hardware.Id}' has an unsupported effect type.",
                            nameof(Hardware));
                }
            }
        }

        foreach (var hardware in Hardware)
        {
            var prerequisites = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (hardware.Prerequisites.IsDefault)
                continue;
            foreach (var prerequisiteId in hardware.Prerequisites)
            {
                if (string.IsNullOrWhiteSpace(prerequisiteId))
                    throw new ArgumentException($"Hardware '{hardware.Id}' contains an empty prerequisite ID.", nameof(Hardware));
                if (string.Equals(prerequisiteId, hardware.Id, StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"Hardware '{hardware.Id}' cannot require itself.", nameof(Hardware));
                if (!prerequisites.Add(prerequisiteId))
                {
                    throw new ArgumentException(
                        $"Hardware '{hardware.Id}' contains duplicate prerequisite '{prerequisiteId}'.",
                        nameof(Hardware));
                }
                if (!hardwareIds.Contains(prerequisiteId))
                {
                    throw new ArgumentException(
                        $"Hardware '{hardware.Id}' references unknown prerequisite '{prerequisiteId}'.",
                        nameof(Hardware));
                }
            }
        }
    }

    private static ImmutableDictionary<AugmentationModifier, double> Effects(
        params (AugmentationModifier Modifier, double Factor)[] effects) =>
        effects.ToImmutableDictionary(effect => effect.Modifier, effect => effect.Factor);
}
