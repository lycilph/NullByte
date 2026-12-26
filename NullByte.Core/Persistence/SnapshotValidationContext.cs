using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Persistence;

internal sealed class SnapshotValidationContext
{
    private readonly Dictionary<ServerId, ServerDefinition> servers;

    public SnapshotValidationContext(GameSetup setup, ImmutableArray<SnapshotDirectory> directories)
    {
        ArgumentNullException.ThrowIfNull(setup);
        Setup = setup;
        Directories = directories;
        servers = setup.Servers.ToDictionary(server => server.Id);
    }

    public GameSetup Setup { get; }

    public GameContent Content => Setup.Content;

    public ImmutableArray<SnapshotDirectory> Directories { get; }

    public bool TryGetServerDefinition(ServerId serverId, out ServerDefinition definition) =>
        servers.TryGetValue(serverId, out definition!);

    public void RegisterServerDefinition(ServerDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        if (!servers.TryAdd(definition.Id, definition))
            throw new ArgumentException($"Save snapshot contains duplicate server ID '{definition.Id}'.");
    }
}
