using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Skills;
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

    public const string OmnitechCompanyId = "omnitech";
    public const string MugCrimeId = "mug";
    public const string BruteSshProgramId = "brutessh";

    public ImmutableArray<NarrativeEntryDefinition> NarrativeEntries { get; init; } = [];

    public ImmutableArray<FacilityDefinition> Facilities { get; init; } = [];

    public ImmutableArray<CourseDefinition> Courses { get; init; } = [];

    public ImmutableArray<CompanyDefinition> Companies { get; init; } = [];

    public ImmutableArray<CrimeDefinition> Crimes { get; init; } = [];

    public ImmutableArray<FactionDefinition> Factions { get; init; } = [];

    public ImmutableArray<AugmentationDefinition> Augmentations { get; init; } = [];

    public ImmutableArray<HardwareDefinition> Hardware { get; init; } = [];

    public ImmutableArray<ProgramDefinition> Programs { get; init; } = [];

    public NarrativeEntryDefinition? FindNarrativeEntry(string id) =>
        NarrativeEntries.FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal));

    public FacilityDefinition? FindFacility(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Facilities.FirstOrDefault(facility =>
                string.Equals(facility.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public CourseDefinition? FindCourse(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Courses.FirstOrDefault(course =>
                string.Equals(course.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public CompanyDefinition? FindCompany(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Companies.FirstOrDefault(company =>
                string.Equals(company.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public CrimeDefinition? FindCrime(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Crimes.FirstOrDefault(crime =>
                string.Equals(crime.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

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

    public ProgramDefinition? FindProgram(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Programs.FirstOrDefault(program =>
                string.Equals(program.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public void Validate()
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

        ValidateFacilitiesAndCourses();
        var companyIds = ValidateCompaniesAndCollectIds();
        ValidateCrimes();
        ValidateFactionContent(companyIds);
        ValidateCompanyRankRequirements(companyIds);
        ValidateAugmentationContent();
        ValidateHardwareContent();
        ValidateProgramContent();
    }

    private void ValidateProgramContent()
    {
        if (Programs.IsDefault)
            throw new ArgumentException("Programs cannot be default.", nameof(Programs));

        var programIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var program in Programs)
        {
            if (program is null)
                throw new ArgumentException("Programs cannot contain null values.", nameof(Programs));
            if (string.IsNullOrWhiteSpace(program.Id) || program.Id != program.Id.Trim())
                throw new ArgumentException("Program IDs must be non-empty and trimmed.", nameof(Programs));
            if (!programIds.Add(program.Id))
                throw new ArgumentException($"Duplicate program ID '{program.Id}'.", nameof(Programs));
            if (string.IsNullOrWhiteSpace(program.Name))
                throw new ArgumentException($"Program '{program.Id}' requires a name.", nameof(Programs));
            if (string.IsNullOrWhiteSpace(program.Description))
                throw new ArgumentException($"Program '{program.Id}' requires a description.", nameof(Programs));
            if (program.Price < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Programs),
                    $"Program '{program.Id}' price cannot be negative.");
            }
            if (program.Effects.IsDefaultOrEmpty)
                throw new ArgumentException($"Program '{program.Id}' requires at least one effect.", nameof(Programs));

            var openedPorts = new HashSet<ServerPort>();
            foreach (var effect in program.Effects)
            {
                switch (effect)
                {
                    case null:
                        throw new ArgumentException(
                            $"Program '{program.Id}' contains a null effect.",
                            nameof(Programs));
                    case OpenServerPortEffect openPort:
                        if (!Enum.IsDefined(openPort.Port))
                        {
                            throw new ArgumentException(
                                $"Program '{program.Id}' has an unknown port.",
                                nameof(Programs));
                        }
                        if (!openedPorts.Add(openPort.Port))
                        {
                            throw new ArgumentException(
                                $"Program '{program.Id}' contains duplicate port '{openPort.Port}'.",
                                nameof(Programs));
                        }
                        break;
                    default:
                        throw new ArgumentException(
                            $"Program '{program.Id}' has an unsupported effect type.",
                            nameof(Programs));
                }
            }
        }
    }

    private void ValidateFacilitiesAndCourses()
    {
        var facilityIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var facility in Facilities)
        {
            if (facility is null)
                throw new ArgumentException("Study facilities cannot contain null values.", nameof(Facilities));
            if (string.IsNullOrWhiteSpace(facility.Id) || facility.Id != facility.Id.Trim())
                throw new ArgumentException("Facility IDs must be non-empty and trimmed.", nameof(Facilities));
            if (!facilityIds.Add(facility.Id))
                throw new ArgumentException($"Duplicate facility ID '{facility.Id}'.", nameof(Facilities));
            if (string.IsNullOrWhiteSpace(facility.Name))
                throw new ArgumentException($"Facility '{facility.Id}' requires a name.", nameof(Facilities));
            if (!double.IsFinite(facility.ExperienceMultiplier) || facility.ExperienceMultiplier <= 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Facilities),
                    $"Facility '{facility.Id}' experience multiplier must be finite and positive.");
            }
            if (facility.CostMultiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Facilities),
                    $"Facility '{facility.Id}' cost multiplier must be positive.");
            }
        }

        var courseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var course in Courses)
        {
            if (course is null)
                throw new ArgumentException("Courses cannot contain null values.", nameof(Courses));
            if (string.IsNullOrWhiteSpace(course.Id) || course.Id != course.Id.Trim())
                throw new ArgumentException("Course IDs must be non-empty and trimmed.", nameof(Courses));
            if (!courseIds.Add(course.Id))
                throw new ArgumentException($"Duplicate course ID '{course.Id}'.", nameof(Courses));
            if (string.IsNullOrWhiteSpace(course.Name))
                throw new ArgumentException($"Course '{course.Id}' requires a name.", nameof(Courses));
            if (course.CostPerSecond < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Courses),
                    $"Course '{course.Id}' cost per second cannot be negative.");
            }
            ValidateSkillRates(course.ExperiencePerSecond, $"Course '{course.Id}'", nameof(Courses));

            var allowedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (course.AllowedFacilityIds.IsDefault)
                continue;
            foreach (var facilityId in course.AllowedFacilityIds)
            {
                if (string.IsNullOrWhiteSpace(facilityId))
                    throw new ArgumentException($"Course '{course.Id}' contains an empty allowed facility ID.", nameof(Courses));
                if (!allowedIds.Add(facilityId))
                    throw new ArgumentException(
                        $"Course '{course.Id}' contains duplicate allowed facility ID '{facilityId}'.", nameof(Courses));
                if (!facilityIds.Contains(facilityId))
                {
                    throw new ArgumentException(
                        $"Course '{course.Id}' references unknown facility '{facilityId}'.", nameof(Courses));
                }
            }
        }
    }

    private HashSet<string> ValidateCompaniesAndCollectIds()
    {
        var companyIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var company in Companies)
        {
            if (company is null)
                throw new ArgumentException("Companies cannot contain null values.", nameof(Companies));
            if (string.IsNullOrWhiteSpace(company.Id) || company.Id != company.Id.Trim())
                throw new ArgumentException("Company IDs must be non-empty and trimmed.", nameof(Companies));
            if (!companyIds.Add(company.Id))
                throw new ArgumentException($"Duplicate company ID '{company.Id}'.", nameof(Companies));
            if (string.IsNullOrWhiteSpace(company.Name))
                throw new ArgumentException($"Company '{company.Id}' requires a name.", nameof(Companies));
            if (string.IsNullOrWhiteSpace(company.Description))
                throw new ArgumentException($"Company '{company.Id}' requires a description.", nameof(Companies));
            if (company.Ranks.IsDefaultOrEmpty)
                throw new ArgumentException($"Company '{company.Id}' requires at least one rank.", nameof(Companies));

            var rankIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var rank in company.Ranks)
            {
                if (rank is null)
                    throw new ArgumentException($"Company '{company.Id}' contains a null rank.", nameof(Companies));
                if (string.IsNullOrWhiteSpace(rank.Id) || rank.Id != rank.Id.Trim())
                    throw new ArgumentException($"Company '{company.Id}' rank IDs must be non-empty and trimmed.", nameof(Companies));
                if (!rankIds.Add(rank.Id))
                    throw new ArgumentException($"Company '{company.Id}' contains duplicate rank ID '{rank.Id}'.", nameof(Companies));
                if (string.IsNullOrWhiteSpace(rank.Name))
                    throw new ArgumentException($"Company '{company.Id}' rank '{rank.Id}' requires a name.", nameof(Companies));
                if (rank.SalaryPerSecond < 0m)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(Companies),
                        $"Company '{company.Id}' rank '{rank.Id}' salary cannot be negative.");
                }
                if (!double.IsFinite(rank.ReputationPerSecond) || rank.ReputationPerSecond < 0d)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(Companies),
                        $"Company '{company.Id}' rank '{rank.Id}' reputation rate must be finite and non-negative.");
                }
                ValidateSkillRates(rank.ExperiencePerSecond, $"Company '{company.Id}' rank '{rank.Id}'", nameof(Companies));
                if (rank.Requirements is null)
                    throw new ArgumentException($"Company '{company.Id}' rank '{rank.Id}' requires requirements.", nameof(Companies));
            }
        }

        return companyIds;
    }

    private void ValidateCompanyRankRequirements(HashSet<string> companyIds)
    {
        foreach (var company in Companies)
        {
            foreach (var rank in company.Ranks)
            {
                ValidateRequirements(
                    rank.Requirements,
                    $"Company '{company.Id}' rank '{rank.Id}'",
                    nameof(Companies),
                    companyIds);
            }
        }
    }

    private void ValidateCrimes()
    {
        var crimeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var crime in Crimes)
        {
            if (crime is null)
                throw new ArgumentException("Crimes cannot contain null values.", nameof(Crimes));
            if (string.IsNullOrWhiteSpace(crime.Id) || crime.Id != crime.Id.Trim())
                throw new ArgumentException("Crime IDs must be non-empty and trimmed.", nameof(Crimes));
            if (!crimeIds.Add(crime.Id))
                throw new ArgumentException($"Duplicate crime ID '{crime.Id}'.", nameof(Crimes));
            if (string.IsNullOrWhiteSpace(crime.Name))
                throw new ArgumentException($"Crime '{crime.Id}' requires a name.", nameof(Crimes));
            if (string.IsNullOrWhiteSpace(crime.Description))
                throw new ArgumentException($"Crime '{crime.Id}' requires a description.", nameof(Crimes));
            if (crime.Duration <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(Crimes), $"Crime '{crime.Id}' duration must be positive.");
            if (!double.IsFinite(crime.SuccessChance) || crime.SuccessChance < 0d || crime.SuccessChance > 1d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(Crimes),
                    $"Crime '{crime.Id}' success chance must be between zero and one.");
            }
            if (crime.MoneyReward < 0m)
                throw new ArgumentOutOfRangeException(nameof(Crimes), $"Crime '{crime.Id}' money reward cannot be negative.");
            ValidateSkillRates(crime.SuccessExperience, $"Crime '{crime.Id}' success experience", nameof(Crimes));
            ValidateSkillRates(crime.FailureExperience, $"Crime '{crime.Id}' failure experience", nameof(Crimes));
        }
    }

    private void ValidateFactionContent(HashSet<string> companyIds)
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
            ValidateRequirements(faction.Requirements, $"Faction '{faction.Id}'", nameof(Factions), companyIds);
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

    private static void ValidateSkillRates(
        ImmutableDictionary<string, double>? rates,
        string owner,
        string parameterName)
    {
        if (rates is null || rates.IsEmpty)
            throw new ArgumentException($"{owner} requires at least one skill experience rate.", parameterName);
        foreach (var (skillId, rate) in rates)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"{owner} references unknown skill '{skillId}'.", parameterName);
            if (!double.IsFinite(rate) || rate < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    parameterName,
                    $"{owner} skill rate for '{skillId}' must be finite and non-negative.");
            }
        }
    }

    private static void ValidateRequirements(
        ProgressionRequirements requirements,
        string owner,
        string parameterName,
        HashSet<string> companyIds)
    {
        if (requirements.Skills is null)
            throw new ArgumentException($"{owner} requirements require a skill map.", parameterName);
        foreach (var (skillId, level) in requirements.Skills)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"{owner} requirements reference unknown skill '{skillId}'.", parameterName);
            if (level < 0)
                throw new ArgumentOutOfRangeException(parameterName, $"{owner} skill requirements cannot be negative.");
        }
        if (requirements.Money < 0m)
            throw new ArgumentOutOfRangeException(parameterName, $"{owner} money requirements cannot be negative.");
        if (requirements.InstalledAugmentations < 0)
            throw new ArgumentOutOfRangeException(parameterName, $"{owner} augmentation requirements cannot be negative.");
        if (!double.IsFinite(requirements.CompanyReputation) || requirements.CompanyReputation < 0d)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                $"{owner} company reputation requirements must be finite and non-negative.");
        }
        var companyId = requirements.CompanyId ?? string.Empty;
        if (companyId.Length > 0 && !companyIds.Contains(companyId))
            throw new ArgumentException($"{owner} requirements reference unknown company '{companyId}'.", parameterName);
        if (requirements.CompanyReputation > 0d && companyId.Length == 0)
            throw new ArgumentException($"{owner} company reputation requirements require a company ID.", parameterName);
    }
}
