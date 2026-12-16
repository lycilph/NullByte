using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Infrastructure;

/// <summary>Explicit all-capabilities catalog for Core integration tests that are not testing progression.</summary>
public sealed class TestProgramCatalogProvider : IProgramCatalogProvider
{
    private static readonly string[] CapabilityIds =
    [
        "player.inspect", "host.controls", "player.profile", "network.scan", "network.analyze",
        "network.connect", "network.inspect", "server.root-access", "server.backdoor", "server.operations",
        "files.navigation", "files.read", "files.manage", "scripts.execute", "scripts.inspect",
        "scripts.control", "botnet.inspect", "botnet.purchase", "botnet.upgrade", "cloud.inspect",
        "cloud.purchase", "cloud.manage", "activities.learn", "activities.work", "activities.crime",
        "activities.manage", "system.dialog", "factions.inspect", "factions.manage",
        "augmentations.inspect", "augmentations.purchase", "prestige.install"
    ];

    public static TestProgramCatalogProvider Instance { get; } = new();

    public ProgramCatalog Load()
    {
        var progression = new GameplayProgressionCatalog(
            CapabilityIds.Select(id => new ProgressionCapability(id, id, id, true, null)).ToImmutableArray(),
            [],
            []);
        return new ProgramCatalog([], progression);
    }
}
