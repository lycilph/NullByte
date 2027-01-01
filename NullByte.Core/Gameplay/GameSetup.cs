using NullByte.Core.Content;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay;

public sealed record ServerDefinition(
    ServerId Id,
    string Hostname,
    decimal StartingMoney,
    decimal MaximumMoney,
    double MinimumSecurity,
    double StartingSecurity,
    double BaseDifficulty,
    int RequiredHackingLevel,
    double GrowthParameter,
    double RamGb,
    ImmutableArray<ServerPort> SupportedPorts = default,
    int RequiredPorts = 0,
    bool StartingRootAccess = false);

public sealed record NetworkLink(ServerId From, ServerId To);

public sealed record InitialFile(ServerId ServerId, string Path, string Content);

/// <summary>Startup definition for a new run: network, seeded files, player start and random seed.</summary>
public sealed record GameSetup
{
    public required ImmutableArray<ServerDefinition> Servers { get; init; }

    public ImmutableArray<NetworkLink> Connections { get; init; } = [];

    public ImmutableArray<InitialFile> Files { get; init; } = [];

    public required ServerId HomeServerId { get; init; }

    public string StartingDirectory { get; init; } = string.Empty;

    public double StartingHackingExperience { get; init; }

    public ulong RandomSeed { get; init; }

    public required BalanceConfig Balance { get; init; }

    public required GameContent Content { get; init; }

    public GameMode Mode { get; init; } = GameMode.Tutorial;

    public ImmutableArray<string> InitialUnlocks { get; init; } = [];

    public void Validate()
    {
        ArgumentNullException.ThrowIfNull(Balance);
        ArgumentNullException.ThrowIfNull(Content);
        ContentValidation.ThrowFirst(ValidateDiagnostics());
    }

    public IReadOnlyList<ContentValidationDiagnostic> ValidateDiagnostics() =>
        ContentValidation.Validate(this);
}
