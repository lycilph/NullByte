using System.Text.Json.Nodes;

namespace NullByte.Infrastructure.Persistence.Serialization;

internal sealed class SaveGameEnvelopeDto
{
    public required int FormatVersion { get; init; }
    public required SaveGamePayloadDto Payload { get; init; }
}

internal sealed class SaveGamePayloadDto
{
    public required DateTimeOffset CreatedAt { get; init; }
    public required decimal PlayerMoney { get; init; }
    public required long SimulationTimeTicks { get; init; }
    public required long AccumulatedTimeTicks { get; init; }
    public required long SimulationTick { get; init; }
    public required double SpeedMultiplier { get; init; }
    public required string ContentId { get; init; }
    public required string ContentVersion { get; init; }

    /// <summary>
    /// Position of the game's random sequence. Optional so saves written before it existed still
    /// load (they continue with a fresh sequence); adding it did not require a format version.
    /// </summary>
    public ulong? RandomState { get; init; }

    public required List<SaveGameServerDto> Servers { get; init; }
    public required List<SaveGameConnectionDto> Connections { get; init; }
    public Dictionary<string, double>? PlayerSkillExperience { get; init; }
    public required List<SaveGameFileDto> Files { get; init; }
    public required List<SaveGameDirectoryDto> Directories { get; init; }
    public required string PlayerWorkingDirectory { get; init; }
    public string? HomeServerId { get; init; }
    public string? CurrentServerId { get; init; }
    public List<string>? DiscoveredServerIds { get; init; }
    public SaveGameBotnetDto? Botnet { get; init; }
    public SaveGameActivityDto? Activity { get; init; }
    public Dictionary<string, double>? CompanyReputation { get; init; }
    public Dictionary<string, SaveGameEmploymentDto>? Employment { get; init; }
    public List<string>? PurchasedProgramIds { get; init; }
    public List<string>? FactionInvited { get; init; }
    public List<string>? FactionJoined { get; init; }
    public Dictionary<string, double>? FactionReputation { get; init; }
    public Dictionary<string, double>? FactionFavor { get; init; }
    public Dictionary<string, int>? InstalledAugmentations { get; init; }
    public List<string>? QueuedAugmentations { get; init; }
    public int AugmentationInstallCount { get; init; }
    public required string ProgressionMode { get; init; }
    public string? ProgressionRunId { get; init; }
    public required List<string> CompletedMilestoneIds { get; init; }
    public bool? HasResolvedHackAttempt { get; init; }
    public List<string>? CompletedDialogueEntryIds { get; init; }
    public List<SaveGameDialogueChoiceSetDto>? CommittedDialogueChoices { get; init; }
    public List<string>? PendingDialogueSceneIds { get; init; }
    public List<SaveGameNarrativeDeliveryDto>? PendingNarrativeDeliveries { get; init; }
    public List<string>? AcknowledgedNarrativeDeliveryIds { get; init; }
    public List<SaveGameScriptProcessDto>? ScriptProcesses { get; init; }
}

internal sealed class SaveGameScriptProcessDto
{
    public required string HostServerId { get; init; }
    public required string Filename { get; init; }
    public List<string>? Args { get; init; }
    public int Threads { get; init; } = 1;

    /// <summary>
    /// Stable identity of the process's storage bucket. Optional so saves written before
    /// script storage existed still load (they restart with a fresh identity); adding it
    /// did not require a format version.
    /// </summary>
    public string? StorageId { get; init; }

    /// <summary>
    /// Identifies the representation used by <see cref="Storage"/>. Missing means the
    /// legacy representation, which recognizes complete tagged envelopes and otherwise
    /// treats JSON objects as user maps.
    /// </summary>
    public string? StorageEncoding { get; init; }

    /// <summary>
    /// Process-local storage contents; null in older saves. Current values use tagged envelopes
    /// so the exact numeric type a script stored survives: raw JSON numbers cannot distinguish
    /// <c>5</c> the int from <c>5</c> the long or <c>5.0</c> the double, and scripts read values
    /// back with unboxing casts such as <c>(int)value</c>. When <see cref="StorageEncoding"/> is
    /// absent, complete envelopes from the interim writer are recognized and other JSON objects
    /// are treated as user maps.
    /// </summary>
    public Dictionary<string, JsonNode?>? Storage { get; init; }
}

internal sealed class SaveGameFileDto
{
    public required string ServerId { get; init; }
    public required string Path { get; init; }
    public required string Content { get; init; }
    public required DateTimeOffset Created { get; init; }
    public required DateTimeOffset Modified { get; init; }
}

internal sealed class SaveGameDirectoryDto
{
    public required string ServerId { get; init; }
    public required string Path { get; init; }
}

internal sealed class SaveGameServerDto
{
    public required string Id { get; init; }
    public required string Hostname { get; init; }
    public required decimal Money { get; init; }
    public required decimal MaximumMoney { get; init; }
    public required double MinimumSecurity { get; init; }
    public required double Security { get; init; }
    public required double RamGb { get; init; }
    public required bool HasRootAccess { get; init; }
    public double BaseDifficulty { get; init; }
    public int RequiredHackingLevel { get; init; } = 1;
    public double GrowthParameter { get; init; }
    public bool HasBackdoor { get; init; }
    public List<string>? SupportedPorts { get; init; }
    public List<string>? OpenedPorts { get; init; }
    public int RequiredPorts { get; init; }
    public bool IsCloudServer { get; init; }
}

internal sealed class SaveGameConnectionDto
{
    public required string FirstServerId { get; init; }
    public required string SecondServerId { get; init; }
}

internal sealed class SaveGameBotnetDto { public double TotalEarned { get; init; } public List<SaveGameBotnetNodeDto> Nodes { get; init; } = []; }
internal sealed class SaveGameBotnetNodeDto { public int Level { get; init; } public int Ram { get; init; } public int Cores { get; init; } }
internal sealed class SaveGameActivityDto { public required string Kind { get; init; } public required string DefinitionId { get; init; } public string? FacilityId { get; init; } public string? CompanyId { get; init; } public string? CareerId { get; init; } public int RankIndex { get; init; } public bool Repeat { get; init; } public string Mode { get; init; } = "Background"; public double DurationSeconds { get; init; } public long ElapsedTicks { get; init; } public double CycleSeconds { get; init; } public double MoneyEarned { get; init; } public double ExperienceEarned { get; init; } public int Attempts { get; init; } public int Successes { get; init; } public string? FactionWorkKind { get; init; } public double FactionFavorAtStart { get; init; } }
internal sealed class SaveGameEmploymentDto { public required string Career { get; init; } public int Rank { get; init; } }

internal sealed class SaveGameDialogueChoiceSetDto
{
    public required string EntryId { get; init; }
    public List<string>? ReplyIds { get; init; }
}

internal sealed class SaveGameNarrativeDeliveryDto
{
    public required string Id { get; init; }
    public required string ContentId { get; init; }
    public required string Act { get; init; }
    public required string Category { get; init; }
    public required string Message { get; init; }
    public required string Scope { get; init; }
    public required long Sequence { get; init; }
}
