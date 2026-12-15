using NullByte.Core.Scripting;
using NullByte.Core.Narrative;
using System.Collections.Immutable;

namespace NullByte.Core.Persistence.Model;

/// <summary>
/// Immutable application-level representation of the state required to restore a game.
/// This type deliberately contains no live Domain objects or serialization-specific metadata.
/// <see cref="GameCreatedAt"/> is when the game was started, not when the snapshot was written;
/// the save time belongs to the slot (see <see cref="GameSaveSlotInfo.SavedAt"/>).
/// </summary>
public sealed record GameSaveSnapshot(
    DateTimeOffset GameCreatedAt,
    decimal PlayerMoney,
    TimeSpan SimulationTime,
    TimeSpan AccumulatedTime,
    long SimulationTick,
    double SpeedMultiplier,
    ImmutableArray<GameSaveServerSnapshot> Servers,
    ImmutableArray<GameSaveConnectionSnapshot> Connections,
    string ContentId,
    string ContentVersion,
    ulong? RandomState = null)
{
    public TimeSpan ElapsedGameTime => SimulationTime + AccumulatedTime;
    public Guid? HomeServerId { get; init; }
    public Guid? CurrentServerId { get; init; }
    public ImmutableArray<Guid> DiscoveredServerIds { get; init; } = [];
    public ImmutableDictionary<string, double> PlayerSkillExperience { get; init; }
        = ImmutableDictionary<string, double>.Empty;
    public ImmutableArray<GameSaveFileSnapshot> Files { get; init; } = [];
    public ImmutableArray<GameSaveDirectorySnapshot> Directories { get; init; } = [];
    public string PlayerWorkingDirectory { get; init; } = "";
    public double BotnetTotalEarned { get; init; }
    public ImmutableArray<GameSaveBotnetNodeSnapshot> BotnetNodes { get; init; } = [];
    public GameSaveActivitySnapshot? Activity { get; init; }
    public ImmutableDictionary<string, double> CompanyReputation { get; init; } = ImmutableDictionary<string, double>.Empty;
    public ImmutableDictionary<string, GameSaveEmploymentSnapshot> Employment { get; init; } = ImmutableDictionary<string, GameSaveEmploymentSnapshot>.Empty;
    public ImmutableArray<string> PurchasedProgramIds { get; init; } = [];
    public ImmutableArray<string> FactionInvited { get; init; } = [];
    public ImmutableArray<string> FactionJoined { get; init; } = [];
    public ImmutableDictionary<string, double> FactionReputation { get; init; } = ImmutableDictionary<string, double>.Empty;
    public ImmutableDictionary<string, double> FactionFavor { get; init; } = ImmutableDictionary<string, double>.Empty;
    public ImmutableDictionary<string, int> InstalledAugmentations { get; init; } = ImmutableDictionary<string, int>.Empty;
    public ImmutableArray<string> QueuedAugmentations { get; init; } = [];
    public int AugmentationInstallCount { get; init; }
    public string ProgressionMode { get; init; } = "Freeplay";
    public Guid? ProgressionRunId { get; init; }
    public ImmutableArray<string> CompletedMilestoneIds { get; init; } = [];
    /// <summary>Defaults to consumed for snapshots from older save formats that lack this field.</summary>
    public bool HasResolvedHackAttempt { get; init; } = true;
    public ImmutableArray<NarrativeDelivery> PendingNarrativeDeliveries { get; init; } = [];
    public ImmutableArray<string> AcknowledgedNarrativeDeliveryIds { get; init; } = [];
    public ImmutableArray<string> CompletedDialogueEntryIds { get; init; } = [];
    public ImmutableArray<GameSaveDialogueChoiceSetSnapshot> CommittedDialogueChoices { get; init; } = [];
    public ImmutableArray<string> PendingDialogueSceneIds { get; init; } = [];

    /// <summary>Launch records of the scripts that were running; they are started anew when the save is loaded.</summary>
    public ImmutableArray<GameSaveScriptProcessSnapshot> ScriptProcesses { get; init; } = [];
}

public sealed record GameSaveActivitySnapshot(string Kind, string DefinitionId, string? FacilityId, string? CompanyId, string? CareerId, int RankIndex, bool Repeat, string Mode, double DurationSeconds, long ElapsedTicks, double CycleSeconds, double MoneyEarned, double ExperienceEarned, int Attempts, int Successes, string? FactionWorkKind = null, double FactionFavorAtStart = 0);
public sealed record GameSaveEmploymentSnapshot(string Career, int Rank);

public sealed record GameSaveFileSnapshot(Guid ServerId, string Path, string Content, DateTimeOffset Created, DateTimeOffset Modified);
public sealed record GameSaveDirectorySnapshot(Guid ServerId, string Path);

public sealed record GameSaveServerSnapshot(
    Guid Id,
    string Hostname,
    decimal Money,
    decimal MaximumMoney,
    double MinimumSecurity,
    double Security,
    double RamGb,
    bool HasRootAccess)
{
    public double BaseDifficulty { get; init; }
    public int RequiredHackingLevel { get; init; } = 1;
    public double GrowthParameter { get; init; }
    public bool HasBackdoor { get; init; }
    public ImmutableArray<string> SupportedPorts { get; init; } = [];
    public ImmutableArray<string> OpenedPorts { get; init; } = [];
    public int RequiredPorts { get; init; }
    public bool IsCloudServer { get; init; }
}

public sealed record GameSaveConnectionSnapshot(Guid First, Guid Second);

public sealed record GameSaveBotnetNodeSnapshot(int Level, int Ram, int Cores);

/// <summary>
/// How to start a script process again, including the contents of its process-local storage.
/// Contains no execution state (locals, pending operations, PID).
/// </summary>
public sealed record GameSaveScriptProcessSnapshot(Guid HostServerId, string Filename, ImmutableArray<string> Args, int Threads)
{
    /// <summary>Stable identity of the process's storage bucket; <see cref="Guid.Empty"/> for records written before script storage existed.</summary>
    public Guid StorageId { get; init; }

    /// <summary>The process-local storage contents at save time; empty by default.</summary>
    public ImmutableDictionary<string, PersistedScriptValue> Storage { get; init; }
        = ImmutableDictionary<string, PersistedScriptValue>.Empty;
}

public sealed record GameSaveDialogueChoiceSetSnapshot(string EntryId, ImmutableArray<string> ReplyIds);
