using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Persistence;

/// <summary>
/// Immutable, versioned save state captured on the game loop and restored into a fresh runtime.
/// </summary>
public sealed record GameSnapshot
{
    public const int CurrentVersion = 15;

    // Defaults are intentionally invalid so deserialized JSON that omits required sections
    // fails shape validation instead of silently restoring fabricated state.
    public int Version { get; init; }

    public GameMode Mode { get; init; }

    public SnapshotClock Clock { get; init; } = null!;

    public ulong RandomState { get; init; }

    public SnapshotPlayer Player { get; init; } = null!;

    public ImmutableArray<SnapshotServer> Servers { get; init; } = [];

    public ImmutableArray<SnapshotFile> Files { get; init; } = [];

    public ImmutableArray<SnapshotDirectory> Directories { get; init; } = [];

    public SnapshotActivity? Activity { get; init; }

    public SnapshotCompanies Companies { get; init; } = null!;

    public SnapshotFactions Factions { get; init; } = null!;

    public SnapshotAugmentations Augmentations { get; init; } = null!;

    public SnapshotHardware Hardware { get; init; } = null!;

    public SnapshotPrograms Programs { get; init; } = null!;

    public SnapshotBotnet Botnet { get; init; } = null!;

    public SnapshotChronicle Chronicle { get; init; } = null!;

    public ImmutableArray<PersistedScriptProcess> Scripts { get; init; }

    internal ImmutableArray<PersistedScriptProcess> Validate(GameSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);

        if (Version != CurrentVersion)
            throw new NotSupportedException($"Save version {Version} is not supported.");
        if (!Enum.IsDefined(Mode))
            throw new ArgumentException($"Save snapshot has an invalid progression mode '{Mode}'.");

        var context = new SnapshotValidationContext(setup, Directories);
        NetworkState.ValidateSnapshot(Servers, context);
        SnapshotClock.Validate(Clock);
        FileSystemState.ValidateSnapshot(Files, Directories, context);
        PlayerState.ValidateSnapshot(Player, context);
        ActivityState.ValidateSnapshot(Activity, context);
        CompanyState.ValidateSnapshot(Companies, context);
        ChronicleState.ValidateSnapshot(Chronicle, context);
        FactionState.ValidateSnapshot(Factions, context);
        AugmentationState.ValidateSnapshot(Augmentations, context);
        HardwareState.ValidateSnapshot(Hardware, context);
        ProgramState.ValidateSnapshot(Programs, context);
        BotnetState.ValidateSnapshot(Botnet, setup.Balance);
        return ScriptState.ValidateSnapshot(
            Scripts,
            serverId => context.TryGetServerDefinition(serverId, out _));
    }
}

public sealed record SnapshotBotnet(ImmutableArray<SnapshotBotnetNode> Nodes, decimal TotalEarned);

public sealed record SnapshotBotnetNode(int Level, int Ram, int Cores);

/// <summary>Requests an immutable save snapshot captured on the game loop.</summary>
public sealed record GetSaveSnapshotQuery : IQuery<GameSnapshot>;
