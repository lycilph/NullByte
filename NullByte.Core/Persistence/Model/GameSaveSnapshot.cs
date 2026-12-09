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
}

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
}

public sealed record GameSaveConnectionSnapshot(Guid First, Guid Second);

public sealed record GameSaveBotnetNodeSnapshot(int Level, int Ram, int Cores);
