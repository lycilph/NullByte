using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;
using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record GameContent
{
    public const string InitializationEntryId = "system.initialization";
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

    public const string OmnitechCompanyId = "omnitech";
    public const string MugCrimeId = "mug";
    public const string BruteSshProgramId = "brutessh";

    public ImmutableArray<NarrativeEntryDefinition> NarrativeEntries { get; init; } = [];

    public ImmutableArray<DiscoveryDefinition> Discoveries { get; init; } = [];

    public ImmutableArray<DialogueEntryDefinition> Dialogues { get; init; } = [];

    public ImmutableArray<UnlockDefinition> Unlocks { get; init; } = [];

    public ImmutableArray<JournalGuideEntryDefinition> JournalGuideEntries { get; init; } = [];

    public ImmutableArray<FacilityDefinition> Facilities { get; init; } = [];

    public ImmutableArray<CourseDefinition> Courses { get; init; } = [];

    public ImmutableArray<CompanyDefinition> Companies { get; init; } = [];

    public ImmutableArray<CrimeDefinition> Crimes { get; init; } = [];

    public ImmutableArray<FactionDefinition> Factions { get; init; } = [];

    public ImmutableArray<AugmentationDefinition> Augmentations { get; init; } = [];

    public ImmutableArray<HardwareDefinition> Hardware { get; init; } = [];

    public ImmutableArray<ProgramDefinition> Programs { get; init; } = [];

    public ImmutableArray<EventRuleDefinition> Rules { get; init; } = [];

    public ImmutableArray<string> MilestoneIds =>
        Rules.IsDefaultOrEmpty
            ? []
            : [.. Rules.Where(rule => rule is not null && rule.Milestone).Select(rule => rule.Id)];

    public NarrativeEntryDefinition? FindNarrativeEntry(string id) =>
        NarrativeEntries.FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal));

    public DiscoveryDefinition? FindDiscovery(string id) =>
        FindTrimmed(Discoveries, id, discovery => discovery.Id);

    public DiscoveryDefinition? FindDiscoveryForFile(string hostname, string path)
    {
        if (string.IsNullOrWhiteSpace(hostname) || string.IsNullOrWhiteSpace(path))
            return null;
        var normalizedHost = hostname.Trim();
        var normalizedPath = path.Trim().Trim('/');
        return Discoveries.FirstOrDefault(discovery =>
            discovery is not null &&
            string.Equals(discovery.Hostname, normalizedHost, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(discovery.Path.Trim('/'), normalizedPath, StringComparison.OrdinalIgnoreCase));
    }

    public DialogueEntryDefinition? FindDialogueEntry(string id) =>
        FindTrimmed(Dialogues, id, entry => entry.Id);

    public UnlockDefinition? FindUnlock(string id) =>
        FindTrimmed(Unlocks, id, unlock => unlock.Id);

    public FacilityDefinition? FindFacility(string id) =>
        FindTrimmed(Facilities, id, facility => facility.Id);

    public CourseDefinition? FindCourse(string id) =>
        FindTrimmed(Courses, id, course => course.Id);

    public CompanyDefinition? FindCompany(string id) =>
        FindTrimmed(Companies, id, company => company.Id);

    public CrimeDefinition? FindCrime(string id) =>
        FindTrimmed(Crimes, id, crime => crime.Id);

    public FactionDefinition? FindFaction(string id) =>
        FindTrimmed(Factions, id, faction => faction.Id);

    public AugmentationDefinition? FindAugmentation(string id) =>
        FindTrimmed(Augmentations, id, augmentation => augmentation.Id);

    public HardwareDefinition? FindHardware(string id) =>
        FindTrimmed(Hardware, id, hardware => hardware.Id);

    public ProgramDefinition? FindProgram(string id) =>
        FindTrimmed(Programs, id, program => program.Id);

    public EventRuleDefinition? FindRule(string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || Rules.IsDefaultOrEmpty)
            return null;
        return Rules.FirstOrDefault(rule =>
            rule is not null &&
            string.Equals(rule.Id, id, StringComparison.Ordinal));
    }

    private static T? FindTrimmed<T>(ImmutableArray<T> items, string? id, Func<T, string> idSelector)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        var trimmed = id.Trim();
        return items.FirstOrDefault(item =>
            item is not null &&
            string.Equals(idSelector(item), trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public void Validate() => Validate(null);

    public void Validate(IReadOnlyCollection<string>? knownServerHostnames)
    {
        var diagnostics = ValidateDiagnostics(knownServerHostnames);
        ContentValidation.ThrowFirst(diagnostics);
    }

    public IReadOnlyList<ContentValidationDiagnostic> ValidateDiagnostics(
        IReadOnlyCollection<string>? knownServerHostnames = null) =>
        ContentValidation.Validate(this, knownServerHostnames);
}